using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    /// <summary>
    /// "Build", per local player: a camera they fly, which picks up furniture, turns and raises it and puts it down. Each
    /// player is either empty-handed or holding one piece.
    /// </summary>
    internal static class BuildMode
    {
        internal const string LeashLine = "Too far. Walk closer to build here.";
        internal const string HomeLine = "Too far from where it belongs. Put it down closer.";
        internal const string BlockedLine = "Something is in the way.";
        internal const string ScriptsWaitLine = "Doors and lamps look the way you built them. Scripts change them again when you leave Build Mode.";
        internal const string OwnLine = "You're standing there. Try another spot.";
        internal const string OtherLine = " is standing there.";
        internal const string FailedLine = "Couldn't put it down. Try again.";
        internal const string GoneLine = "That piece is gone.";
        internal const string SeatedLine = "Get out first, then build.";
        internal const string CantLine = "You can't build right now.";
        internal const string OfflineLine = Overlay.OfflineOnly;   // MapOverlay's reason
        internal const string SpotLine = "A mission happens here. Put it somewhere else.";
        internal const string NoneLine = "Couldn't make that. Try again.";
        internal const string InteriorLine = "New furniture can't go in here yet.";
        internal const string HouseInteriorLine = "A house can't go in here.";
        internal const string NowhereLine = "It can't go there.";   // a new piece has no place it belongs
        internal const string NotYetLine = "Can't build that yet. Try again in a moment.";
        internal const string HouseKey = "kit.house";   // MapOverlay's key for the ready-made small house
        internal const string SpawnKey = "spawn";   // and for the spawn point
        internal const string SeaKey = "kit.sea", JettyKey = "kit.jetty";   // and for what goes on the water
        internal const string CopyLine = AgainRules.CopyLine;
        internal const string SpawnPutLine = "If you get knocked out near here, you come back here.";
        internal const string InUseLine = "Someone is using this.";
        internal const string NotYetTuneLine = "Not everything is loaded yet. Try again in a moment.";

        private const float WantedFor = 2f;   // how long a press waits for a tree to be cut loose
        private const float Lean = 30f, EaseTime = 0.08f, MenuWait = 2f, MessageSeconds = 3f;
        private const float NewAt = 3f, NewFarthest = 25f;   // metres ahead of the camera: farther for a big one
        private const float TapStep = 45f, SpinAfter = 0.25f, SpinSpeed = 90f;   // degrees; SpinSpeed a second

        internal static readonly ModHint D = new ModHint(ModFlyButton.Delete, "Delete"), T = new ModHint(ModFlyButton.TurnFine, "Turn a little");

        private static readonly ModHint[] EmptyHints =
        {
            new ModHint(MenuKeys.Open, MenuKeys.OpenText),
            new ModHint(ModFlyButton.FlyDown, ""), new ModHint(ModFlyButton.FlyUp, "Down, up"),
            new ModHint(ModFlyButton.Undo, ""), new ModHint(ModFlyButton.Redo, "Undo, redo"),
            new ModHint(ModFlyButton.Back, "Leave"),
        };
        private static readonly ModHint[] PointingHints =
        {
            new ModHint(ModFlyButton.Use, "Pick up"), new ModHint(ModFlyButton.Extra1, "Change"), D,
            new ModHint(ModFlyButton.FlyDown, ""), new ModHint(ModFlyButton.FlyUp, "Down, up"),
            new ModHint(ModFlyButton.Undo, ""), new ModHint(ModFlyButton.Redo, "Undo, redo"),
            new ModHint(ModFlyButton.Back, "Leave"),
        };
        private static readonly ModHint[] LockedHints =
        {
            new ModHint(ModFlyButton.Use, "Why locked?"),
            new ModHint(ModFlyButton.FlyDown, ""), new ModHint(ModFlyButton.FlyUp, "Down, up"),
            new ModHint(ModFlyButton.Undo, ""), new ModHint(ModFlyButton.Redo, "Undo, redo"),
            new ModHint(ModFlyButton.Back, "Leave"),
        };
        private static readonly ModHint[] HoldingHints =
        {
            new ModHint(ModFlyButton.Use, "Put down"),
            new ModHint(ModFlyButton.TurnLeft, ""), new ModHint(ModFlyButton.TurnRight, "Turn"), T,
            new ModHint(ModFlyButton.Raise, ""), new ModHint(ModFlyButton.Lower, "Up, down"),
            new ModHint(ModFlyButton.Back, "Cancel"), D, new ModHint(ModFlyButton.Extra1, "Colour"), new ModHint(MenuKeys.Open, MenuKeys.OpenText),
            new ModHint(ModFlyButton.Undo, ""), new ModHint(ModFlyButton.Redo, "Undo, redo"),
        };

        // Pointing at something there can be another one of.
        private static readonly ModHint[] PointingCopyHints = WithCopy(PointingHints);
        private static readonly ModHint[] LockedCopyHints = WithCopy(LockedHints);

        private static ModHint[] WithCopy(ModHint[] hints) =>
            hints.Take(1).Concat(new[] { new ModHint(ModFlyButton.TurnRight, AgainRules.CopyText) }).Concat(hints.Skip(1)).ToArray();

        // For a piece that stays at its own height: nothing to raise or lower.
        private static readonly ModHint[] LevelHints =
            HoldingHints.Where(h => h.Button != ModFlyButton.Raise && h.Button != ModFlyButton.Lower).ToArray();

        // For a piece that keeps its colour.
        private static readonly ModHint[] PlainHoldingHints = HoldingHints.Where(h => h.Button != ModFlyButton.Extra1).ToArray();
        private static readonly ModHint[] PlainLevelHints = LevelHints.Where(h => h.Button != ModFlyButton.Extra1).ToArray();

        // For a wall or a roof with no slot in reach: it can't be put down.
        internal static readonly ModHint[] HangingHints = HoldingHints.Where(h => h.Button != ModFlyButton.Use).ToArray();
        internal static readonly ModHint[] PlainHangingHints = PlainHoldingHints.Where(h => h.Button != ModFlyButton.Use).ToArray();

        // The same, for what can be fine tuned once it's down.
        private static readonly ModHint[] TunedHoldingHints = WithTune(HoldingHints), TunedPlainHints = WithTune(PlainHoldingHints);
        private static readonly ModHint[] TunedLevelHints = WithTune(LevelHints), TunedPlainLevelHints = WithTune(PlainLevelHints);

        internal const string HoldTune = "Hold: fine tune";

        private static ModHint[] WithTune(ModHint[] hints) =>
            hints.Take(1).Concat(new[] { new ModHint(ModFlyButton.Use, HoldTune) }).Concat(hints.Skip(1)).ToArray();

        private static readonly ModHint[] PickHints =
        {
            new ModHint(ModFlyButton.Use, "Take this colour"), new ModHint(ModFlyButton.Back, "Back"),
        };
        private static readonly ModHint[] PickPartHints =
        {
            new ModHint(ModFlyButton.Use, "Take this colour"), new ModHint(ModFlyButton.Extra1, "Other part"), new ModHint(ModFlyButton.Back, "Back"),
        };
        internal const float ReadEvery = 0.2f;

        // The eyedropper: the colour window is away, and this is what it asked for.
        internal sealed class Picking
        {
            internal ModWorldObject Target;   // the piece being coloured
            internal Action<string> Take;
            internal Action Back;
            internal ModWorldObject Aimed;
            internal int Parts, Part = 1;   // of the aimed piece
            internal Color32? Seen;   // the screen's colour there
            internal float ReadAt;
            internal bool Reading;
            internal bool Pressed;   // A on the screen's colour: the next read is the one taken
            internal Color32? Got;
        }

        internal sealed class Session
        {
            internal ModPlayer Player;
            internal ModFlyCamera Camera;
            internal ModWorldObject Held;
            internal Quaternion Picked, ShownRotation;   // its rotation at pick-up; the pose it was last moved to
            internal Vector3 Shown;
            internal float Turn, Raise;
            internal float MarkerRaise;   // what Ctrl and the wheel added to the last marker: one that belongs to it starts with it
            internal float Snap;   // the wall's straightening, on top of Turn
            internal bool Free;    // turned by hand: walls don't straighten it
            internal ModWorldObject Pointed;
            internal ModWorldObject FarPointed;   // what's pointed at when it's a marker too far to carry
            internal ModWorldObject DeleteNext;   // to be deleted once it's back in its place, and since when it has waited
            internal float DeleteAt;
            internal bool DeleteWhole;   // the building it's in is asked about, not the thing alone
            internal ModWorldObject Wanted;   // a tree Use was pressed on before it was cut loose, and when
            internal float WantedAt;
            internal float LetGo;   // when a piece was last put down or cancelled by the player
            internal bool Taking;   // a new piece is on its way
            internal int TakeNo;   // counts the takes and their cancels: what an older one brings is discarded
            internal int ColourTake = -1;   // the take whose piece opens its colours once it's in the hand
            internal bool Colourable;   // what's held can be coloured
            internal bool Tunable;   // and can be fine tuned once it's down: a kit is gone by then, split into its parts
            internal Picking Pick;
            internal readonly Hidden<Renderer> Unseen = new Hidden<Renderer>();   // the held thing's, under the eyedropper
            internal ModWorldObject UnseenOf;
            internal readonly Hidden<Renderer> Gone = new Hidden<Renderer>();   // of what the slot shown would replace
            internal Slot GoneFor;
            internal bool GoneAgain;   // another player showed what may be theirs to hide
            internal bool New;   // what's held was taken new, not picked up
            internal bool CameByItself;   // taken again after a put-down, and not turned, raised or put down since
            internal bool AgainComing;   // what's on its way was asked for by a put-down, not by the player
            internal bool TurnWaits;   // the turn button asked for another one and hasn't been let go
            internal bool LeftWaits;   // the same for the other one, after the last thing again
            internal ModWorldObject CopyFor;   // the pointed thing Copy was worked out for
            internal string Copy;
            internal bool House;    // what's held is a whole house: it stands on the ground under it
            internal bool Big;      // a big standing thing: it stands on the ground under it too
            internal float Lowest;   // how far down what's held can be lowered
            internal bool NewSpawn;   // what's held is a spawn point that hasn't been put down yet
            internal float? Level;   // what's held stays at this height, over the water or not
            internal int? MenuAt;    // the frame the Build menu was asked for: it opens in a later one
            internal readonly Snapping.State Slots = new Snapping.State();
            internal readonly HoldA Press = new HoldA();   // the A that put something down, or started a row
            internal HoldEvent Event;   // what became of it in this frame
            internal Next Next;   // what comes into the hand once A is let go
            internal ModWorldObject JustPut;   // what that A put down: holding on takes it to fine tuning
            internal readonly FineTune.State Fine = new FineTune.State();
            internal float ActedAt = float.MinValue;   // when this player last pressed something or flew
            internal readonly BuildingHand.State Building = new BuildingHand.State();
            internal Linking.State Link = new Linking.State();
            internal bool Painting, PaintFromBuild;   // Paint Mode is on; it was entered from building, so Back returns there
            internal readonly PaintMode.State Paint = new PaintMode.State();
        }

        // The same again after a put-down: asked for while the thing was still in the hand.
        internal sealed class Next
        {
            internal string Key, Colour, Colour2;
            internal Paint Back;   // a two-sided wall's other side
            internal string Light;   // a lamp's own light colour and brightness
            internal float? Brightness;
            internal float[] Size, Hole;
            internal MapItem Marker;
        }

        /// <summary>
        /// A was held after putting something down: true when it takes over, and then nothing comes into the hand until it's
        /// done. For fine tuning.
        /// </summary>
        internal static Func<ModPlayer, ModWorldObject, bool> HeldLong;

        private struct Waiting
        {
            internal int Frame;
            internal float Since;
            internal bool Paint;
        }

        private const string FailedDelete = "Couldn't delete it. Try again.";
        private const float DeleteWait = 2f;

        private const string NoUndoLine = "Nothing to undo.", NoRedoLine = "Nothing to redo.";

        private static readonly Dictionary<ModPlayer, Session> Sessions = new Dictionary<ModPlayer, Session>();
        private static readonly Dictionary<ModPlayer, Waiting> Pending = new Dictionary<ModPlayer, Waiting>();
        private static readonly Dictionary<string, float> Said = new Dictionary<string, float>();

        // For the self-test.
        internal static bool NoMenuAtStart;   // the parts written before building began with the menu
        internal static bool NoAgain;   // the parts written before a put-down took the same again
        internal static bool CameByItself(ModPlayer p) => p != null && Sessions.TryGetValue(p, out var s) && s.CameByItself;
        internal static int Ends;
        internal static ModFlyEnd LastEnd;
        internal static Session SessionOf(ModPlayer p) => p != null && Sessions.TryGetValue(p, out var s) ? s : null;
        internal static IEnumerable<Session> All => Sessions.Values;

        /// <summary>A window or a question of ours has just closed: its press mustn't leave or pick anything up.</summary>
        internal static void Settle(ModPlayer p)
        {
            if (SessionOf(p) is Session s) s.LetGo = Time.unscaledTime;
        }

        internal static bool ButtonsUp(ModFlyCamera c) => TuneRules.ButtonsUp(c.HeldFor(ModFlyButton.Use), c.HeldFor(ModFlyButton.Back),
            c.HeldFor(ModFlyButton.Extra1), c.Pressed(ModFlyButton.Use), c.Pressed(ModFlyButton.Back), c.Pressed(ModFlyButton.Extra1));
        internal static ModFlyCamera CameraOf(ModPlayer p) => p != null && Sessions.TryGetValue(p, out var s) ? s.Camera : null;
        internal static ModWorldObject HeldBy(ModPlayer p) => p != null && Sessions.TryGetValue(p, out var s) ? s.Held : null;

        internal static float TurnOf(ModPlayer p) => p != null && Sessions.TryGetValue(p, out var s) ? s.Turn + s.Snap : 0f;

        /// <summary>The player's own turning, without the wall's straightening.</summary>
        internal static float HandTurnOf(ModPlayer p) => p != null && Sessions.TryGetValue(p, out var s) ? s.Turn : 0f;

        private static readonly ModFlyButton[] Buttons = (ModFlyButton[])Enum.GetValues(typeof(ModFlyButton));

        /// <summary>
        /// Somebody in Build Mode has something in hand, on its way or in fine tuning, or pressed or flew just now: no picture
        /// is made ahead meanwhile. Asked every frame, which is how a press is remembered.
        /// </summary>
        internal static bool AnyoneBusy()
        {
            bool busy = false;
            foreach (var s in Sessions.Values)
            {
                bool acts = s.Camera.MoveInput != Vector3.zero;
                foreach (var button in Buttons) acts |= s.Camera.Pressed(button) || s.Camera.HeldFor(button) > 0f;
                if (acts) s.ActedAt = Time.unscaledTime;
                busy |= s.Held != null || s.Taking || s.Next != null || s.JustPut != null || s.Pick != null || s.Fine.Busy || Linking.Busy(s)
                    || s.Paint.Stroke != null
                    || Time.unscaledTime - s.ActedAt < IconPace.ActedFor;
            }
            return busy;
        }

        /// <summary>Nothing in the hand, on its way or half done: Paint Mode can start.</summary>
        internal static bool CanPaintNow(Session s) => s.Held == null && !s.Taking && s.Next == null && s.JustPut == null && s.Pick == null
            && s.DeleteNext == null && !s.Fine.Busy && !s.Building.Busy && !Linking.Busy(s);

        /// <summary>Anybody in a session, or starting one. Paint Mode counts.</summary>
        internal static bool AnyBuilding => Sessions.Count > 0 || Pending.Count > 0;

        /// <summary>Flying, or about to start.</summary>
        internal static bool IsBuilding(ModPlayer p) => p != null && (Sessions.ContainsKey(p) || Pending.ContainsKey(p));

        /// <summary>
        /// From the Tab menu: close it, then start once it's gone, painting when asked. For a player who already flies it
        /// switches between building and painting.
        /// </summary>
        internal static void Request(ModPlayer player, bool paint = false)
        {
            if (player == null) return;
            if (Overlay.SessionSays is string open) { Say(player, open); return; }
            if (ModeRule.Refusal(ModGameMode.Allows(ModeRule.Feature), ModGameMode.Current?.Name) is string game) { Say(player, game); return; }
            if (Sessions.TryGetValue(player, out var running))
            {
                Switch(running, paint);
                return;
            }
            if (Pending.ContainsKey(player)) return;
            if (!Overlay.CanEdit) { Say(player, Overlay.WhyNot); return; }
            Pending[player] = new Waiting { Frame = Time.frameCount, Since = Time.realtimeSinceStartup, Paint = paint };
            ModMenu.Close(player);
        }

        private static void Switch(Session s, bool paint)
        {
            var turn = PaintRules.Entry(paint, s.Painting, s.Painting || CanPaintNow(s));
            if (turn == EntryTurn.Nothing || !s.Camera.Active) return;
            ModMenu.Close(s.Player);
            if (turn == EntryTurn.PutDown) Say(s.Player, PaintRules.HandFull);
            else if (turn == EntryTurn.ToBuild)
            {
                PaintWindow.Close(s.Player);
                PaintMode.ToBuilding(s);
            }
            else
            {
                BuildMenu.Close(s.Player);
                ColourWindow.Close(s.Player);
                DeleteQuestion.Close(s.Player);
                FurnitureWindow.Close(s.Player);
                PaintMode.Enter(s, true);
            }
        }

        internal static void Start(ModPlayer player, bool paint = false)
        {
            if (player == null || Sessions.ContainsKey(player)) return;
            // A mode can take control while a request waits.
            if (ModeRule.Refusal(ModGameMode.Allows(ModeRule.Feature), ModGameMode.Current?.Name) is string game) { Say(player, game); return; }
            if (!Overlay.CanEdit)
            {
                Say(player, StartRules.Refusal(Overlay.WhyNot, OfflineLine, Overlay.NotHere, CantLine));
                return;
            }
            var session = new Session { Player = player };
            var camera = ModFlyCamera.Start(Plugin.Instance, player, new ModFlyOptions { Ended = why => Ended(session, why) });
            if (!camera.Active)
            {
                Plugin.L.LogInfo($"Build didn't start: {camera.Error}");
                Say(player, player.IsSeated == true ? SeatedLine : CantLine);
                return;
            }
            session.Camera = camera;
            if (!NoMenuAtStart && !paint) session.MenuAt = Time.frameCount;
            Sessions[player] = session;
            if (Overlay.ScriptsShow) Say(player, ScriptsWaitLine);
            if (paint) PaintMode.Enter(session, false);
            Overlay.ShowSpawns(true);   // before anything can be taken in hand
        }

        /// <summary>From the Build menu: a new piece ahead of the camera, carried once it's there.</summary>
        internal static void Take(ModPlayer player, string prefabId)
        {
            if (player != null && Sessions.TryGetValue(player, out var s) && s.Camera.Active) Take(s, prefabId, null, null, false);
        }

        /// <summary>From the Build menu's X: the same take, and its colours open once it's in the hand.</summary>
        internal static void TakeForColour(ModPlayer player, string key)
        {
            if (player == null || !Sessions.TryGetValue(player, out var s) || !s.Camera.Active) return;
            s.ColourTake = s.TakeNo + 1;   // any later take or cancel counts on, and this one is forgotten
            if (Catalogue.Find(key)?.Kind != Catalogue.Part)
            {
                Take(s, key, null, null, false);
                return;
            }
            TakeShape(s, key, null, null, false, NotYetLine);
            if (s.TakeNo == s.ColourTake && s.Held != null) ColourWindow.Open(player, s.Held, null);
        }

        /// <summary>The eyedropper, for a player who builds. False when they don't.</summary>
        internal static bool StartPick(ModPlayer player, ModWorldObject target, Action<string> take, Action back)
        {
            if (player == null || !Sessions.TryGetValue(player, out var s) || !s.Camera.Active) return false;
            s.Pick = new Picking { Target = target, Take = take, Back = back };
            return true;
        }

        /// <summary>Another player who is picking a colour for this piece, or null.</summary>
        internal static ModPlayer PickerOf(ModPlayer player, ModWorldObject o) =>
            Sessions.Values.FirstOrDefault(s => s.Pick != null && s.Pick.Target == o && !s.Player.Equals(player))?.Player;

        internal static bool IsPicking(ModPlayer p) => p != null && Sessions.TryGetValue(p, out var s) && s.Pick != null;

        private static void EndPick(Session s)
        {
            s.Pick = null;
            ShowHeld(s);
            ModHints.SetSwatch(Plugin.Instance, s.Player, null);
        }

        // The held thing hangs right where the eye looks, so under the eyedropper it isn't drawn. The rays already pass it:
        // holding switches its colliders off.
        private static void HideHeld(Session s)
        {
            if (s.UnseenOf == s.Held) return;
            ShowHeld(s);   // no longer in the hand: it's seen again
            if (s.Held == null || !s.Held.IsValid) return;
            s.Unseen.Hide(s.Held.GameObject.GetComponentsInChildren<Renderer>(true), r => r.enabled, (r, on) => r.enabled = on);
            s.UnseenOf = s.Held;
        }

        private static void ShowHeld(Session s)
        {
            s.Unseen.Restore(r => r != null, (r, on) => r.enabled = on);
            s.UnseenOf = null;
        }

        // Aim, A takes, B goes back. Nothing is carried or moved: what's in the hand stays where it hangs.
        private static void PickStep(Session s)
        {
            var pick = s.Pick;
            var camera = s.Camera;
            if (camera.AtRange) Say(s.Player, LeashLine);
            if (!pick.Target.IsValid)
            {
                EndPick(s);
                return;
            }
            // An outline would be read with the colour.
            ModWorldObjects.Highlight(s.Player, null);
            HideHeld(s);
            if (camera.Pressed(ModFlyButton.Back))
            {
                EndPick(s);
                s.LetGo = Time.unscaledTime;
                pick.Back();
                return;
            }
            var aimed = ModWorldObjects.At(camera.Aim, Aim.Range);
            if (aimed != pick.Aimed)
            {
                pick.Aimed = aimed;
                pick.Parts = aimed == null ? 0 : Overlay.ColourParts(aimed);
                pick.Part = 1;
            }
            if (pick.Parts == 2 && camera.Pressed(ModFlyButton.Extra1)) pick.Part = 3 - pick.Part;
            // A piece we know says its real colour; anything else is read off the screen, light and shade included.
            Color32? known = pick.Parts > 0 && aimed.IsValid ? Overlay.ShownColour(aimed, pick.Part) : null;
            if (known != null) pick.Pressed = false;   // the aim moved onto a known piece before the read came
            var shown = known ?? pick.Seen;
            ModHints.Set(Plugin.Instance, s.Player, "", known != null && pick.Parts == 2 ? PickPartHints : PickHints, false);
            ModHints.SetSwatch(Plugin.Instance, s.Player, shown);
            Color32? take = pick.Pressed ? pick.Got : null;
            if (camera.Pressed(ModFlyButton.Use) && !pick.Pressed)
            {
                if (known != null) take = known;
                else
                {
                    pick.Pressed = true;
                    pick.Got = null;
                }
            }
            if (known == null && !pick.Reading && (pick.Pressed ? pick.Got == null : Time.unscaledTime >= pick.ReadAt)) Read(s.Player, pick);
            if (!(take is Color32 c)) return;
            EndPick(s);
            pick.Take(ColourText.Hex(c.r, c.g, c.b));
        }

        private static void Read(ModPlayer player, Picking pick)
        {
            pick.Reading = true;
            pick.ReadAt = Time.unscaledTime + ReadEvery;
            bool pressed = pick.Pressed;   // one asked for before the press isn't the press's
            ScreenColour.Read(player, colour =>
            {
                pick.Reading = false;
                if (colour == null)
                {
                    if (pressed) pick.Pressed = false;   // nothing to take: press again
                    return;
                }
                pick.Seen = colour;
                if (pressed) pick.Got = colour;
            });
        }

        private static float Ahead(string key)
        {
            var item = Catalogue.Find(key);
            float farthest = item?.Kind == 'S' || item?.Kind == 'V' ? Aim.FarthestReach : NewFarthest;   // a house must not arrive round the camera
            return Mathf.Min(farthest, Mathf.Max(NewAt, item?.Size ?? 0f));
        }

        // An object of the game or a shape, with colours of its own, a shape with its size too; byItself: the same again after a put-down.
        private static void TakeKey(Session s, string key, string colour, string colour2, float[] size, bool byItself, float[] hole = null,
            Quaternion? turn = null, Paint back = null, string light = null, float? brightness = null)
        {
            if (Catalogue.Find(key)?.Kind == Catalogue.Part) TakeShape(s, key, colour, size, byItself, NoneLine, hole, turn, back, colour2, light, brightness);
            else Take(s, key, colour, colour2, byItself, turn);
        }

        // What was just taken is a copy of this marker or start place; anything else: nothing to hand on.
        private static void HandOn(Session s, MapItem marker)
        {
            if (marker != null && s.Held != null) Overlay.CopyMarker(s.Held, marker);
            // As high as the last one. A new one from the Build window starts low: at 200 m it would be out of sight.
            if (marker != null) s.Raise = s.MarkerRaise;
        }

        private static void Take(Session s, string prefabId, string colour, string colour2, bool byItself, Quaternion? turn = null)
        {
            PutBack(s);
            CancelTake(s);
            if (s.Held != null) Cancel(s);
            var aim = s.Camera.Aim;
            var back = -aim.direction;
            back.y = 0f;
            var rotation = (turn ?? (back.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(back) : Quaternion.identity)) * Overlay.OwnTurn(prefabId);
            s.Taking = true;
            s.AgainComing = byItself;
            s.Wanted = null;
            int no = s.TakeNo;
            Overlay.Take(prefabId, aim.origin + aim.direction * Ahead(prefabId), rotation, (result, o) =>
            {
                if (no != s.TakeNo) Overlay.Discard(o);   // cancelled, or another was asked for
                else
                {
                    Taken(s, result, o, colour, colour2, byItself);
                    if (no == s.ColourTake && s.Held == o && o != null) ColourWindow.Open(s.Player, o, null);
                }
            });
        }

        // What's on its way, if anything, isn't wanted any more.
        private static void CancelTake(Session s)
        {
            s.TakeNo++;
            s.Taking = false;
            s.Next = null;
            s.JustPut = null;
        }

        private static void Taken(Session s, ModRespawnResult result, ModWorldObject o, string colour, string colour2, bool byItself)
        {
            s.Taking = false;
            bool running = Sessions.TryGetValue(s.Player, out var now) && now == s;
            if (result != ModRespawnResult.Done || o == null)
            {
                if (running) Say(s.Player, NoneLine);
                return;
            }
            if (running && s.Held == null && o.IsValid)
            {
                Overlay.DressNew(o, colour, colour2);
                Carried(s, o, o.GameObject.transform.position, o.GameObject.transform.rotation, o.GameObject.transform.rotation);
                s.New = true;
                s.CameByItself = byItself;
            }
            else Overlay.Discard(o);
        }

        /// <summary>From the Build menu: a shape, carried at once. The house hangs where it would stand, facing the player.</summary>
        internal static void TakeShape(ModPlayer player, string key)
        {
            if (player != null && Sessions.TryGetValue(player, out var s) && s.Camera.Active) TakeShape(s, key, null, null, false, NotYetLine);
        }

        private static void TakeShape(Session s, string key, string colour, float[] size, bool byItself, string failed, float[] hole = null,
            Quaternion? turn = null, Paint otherSide = null, string colour2 = null, string light = null, float? brightness = null)
        {
            PutBack(s);
            CancelTake(s);
            if (s.Held != null) Cancel(s);
            var aim = s.Camera.Aim;
            var back = -aim.direction;
            back.y = 0f;
            // A spawn point's arrow points away from the camera: the way the builder looks.
            var rotation = turn ?? (back.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(key == SpawnKey || Shapes.IsMarker(key) ? -back : back) : Quaternion.identity);
            s.Wanted = null;
            // A copy built larger than the menu's arrives farther off.
            float ahead = size == null ? Ahead(key) : Mathf.Min(NewFarthest, Mathf.Max(Ahead(key), Mathf.Max(size[0], size[2])));
            var position = aim.origin + aim.direction * ahead;
            var o = Overlay.TakeShape(key, position, rotation, size, hole);
            if (o == null)
            {
                Say(s.Player, failed);
                return;
            }
            Overlay.DressNew(o, colour, colour2, otherSide);
            Overlay.LightNew(o, light, brightness);
            bool house = key == HouseKey;
            float? level = Overlay.ShapeLevel(o);
            if (house && StandHouse(s, o, rotation) is Vector3 stand && o.MoveHeld(stand, rotation)) position = stand;
            if (level is float height)
            {
                var sea = Aim.Sea(s.Camera.Aim, height);
                if (o.MoveHeld(sea, rotation)) position = sea;
            }
            Carried(s, o, position, rotation, rotation);
            s.House = house;
            s.Level = level;
            s.NewSpawn = key == SpawnKey;
            s.New = true;
            s.CameByItself = byItself;
        }

        internal static Vector3? StandHouse(Session s, ModWorldObject o, Quaternion rotation)
        {
            var half = new Vector2(o.LocalBox.extents.x, o.LocalBox.extents.z);
            var ahead = rotation * Vector3.forward;
            return Aim.Stand(s.Camera.Aim, Aim.KitReach, half, Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, Aim.FloorLift,
                ModWorldObjects.Surface);
        }

        /// <summary>Where the cameras that are flying are: furniture is brought back round them too.</summary>
        internal static IEnumerable<Vector3> Cameras() =>
            Sessions.Values.Where(s => s.Camera.Active).Select(s => s.Camera.Aim.origin);

        /// <summary>The world is unloading; the cameras end by themselves.</summary>
        internal static void Clear()
        {
            foreach (var s in Sessions.Values.ToList())
            {
                ShowHeld(s);
                PaintMode.Leave(s);
                PutBack(s);   // while what's held is still there
            }
            Pending.Clear();
            Said.Clear();
            Again.Forget();
        }

        /// <summary>On <see cref="ModGameMode.Changed"/>, at once: the mode's map comes two frames later and finds nobody building.</summary>
        internal static void CloseForMode() =>
            ModeRule.Changed(ModGameMode.Allows(ModeRule.Feature), ModGameMode.Current?.Name, Pending.Keys, Pending.Clear,
                Sessions.Values, s => s.Player, p => FurnitureWindow.KeepTyped(p), BuildMenu.Close, Leave, Say,
                e => Plugin.L.LogError("Closing Build Mode for a game mode failed: " + e));

        internal static void Tick()
        {
            Overlay.ShowSpawns(Sessions.Count > 0 || Pending.Count > 0);   // also after an error or a world left
            if (Pending.Count > 0) StartWaiting();
            if (Sessions.Count == 0) return;
            Again.Tick();
            foreach (var s in Sessions.Values.ToList())
            {
                try
                {
                    if (!ModGameMode.Allows(ModeRule.Feature)) Leave(s);   // closing for the mode failed, or it was missed
                    else if (!Overlay.CanEdit)
                    {
                        string why = Overlay.WhyNot;
                        if (why == OfflineLine || StartRules.ForLoadedMap(why)) Say(s.Player, why);
                        Leave(s);
                    }
                    else if (s.Camera.Active)
                    {
                        var under = Windows(s);
                        if (under == UnderWindows.PutBack) Interrupted(s);
                        else if (under == UnderWindows.Wait) s.LetGo = Time.unscaledTime;   // the press that closes it mustn't leave
                        else
                        {
                            Step(s);
                            SeeReplaced(s);   // after whatever the frame did, however it ended
                        }
                    }
                }
                catch (Exception e)
                {
                    Plugin.L.LogError("Building ended after an error: " + e);
                    try { Leave(s); }
                    catch (Exception again) { Plugin.L.LogError("Ending it failed too: " + again); }
                }
            }
        }

        private static void StartWaiting()
        {
            foreach (var pair in Pending.ToList())
            {
                var player = pair.Key;
                if (!player.IsValid) { Pending.Remove(player); continue; }
                if (Time.frameCount > pair.Value.Frame && !ModMenu.IsOpen(player))
                {
                    Pending.Remove(player);
                    Start(player, pair.Value.Paint);
                }
                else if (Time.realtimeSinceStartup - pair.Value.Since > MenuWait)
                {
                    Pending.Remove(player);
                    Say(player, CantLine);
                }
            }
        }

        // Whatever is being worked on that isn't a single piece in the hand goes back.
        private static void PutBack(Session s)
        {
            s.JustPut = null;
            FineTune.Drop(s);
            BuildingHand.Drop(s);
            Linking.Drop(s);
        }

        // The pause menu or the options, over everything. The canvas is one for the whole game; it knows who opened it.
        private static UnderWindows Windows(Session s)
        {
            var pause = UnitySingleton<UIPauseMenuCanvas>.GetRawInstance();
            bool paused = pause && pause.IsShowing();
            var options = UnitySingleton<UIOptionsCanvas>.GetRawInstance();
            var opener = paused ? Opener(pause) : null;
            return HandRules.Under(paused, options && options.IsShowing(), opener != null, opener != null && opener == s.Player.GameController as UnityEngine.Object);
        }

        // Private in the game: a field, or on IL2CPP the property the interop assembly has in its place. Null when it can't be read.
        private static UnityEngine.Object Opener(UIPauseMenuCanvas pause)
        {
            const BindingFlags all = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            const string name = "playerController";
            var property = typeof(UIPauseMenuCanvas).GetProperty(name, all);
            object value = property != null ? property.GetValue(pause) : typeof(UIPauseMenuCanvas).GetField(name, all)?.GetValue(pause);
            var opener = value as UnityEngine.Object;
            return opener ? opener : null;
        }

        // A window of the game is open: what's in the hand or being tuned goes back, and no button is read under it.
        private static void Interrupted(Session s)
        {
            PaintMode.Drop(s);
            ColourWindow.Close(s.Player);   // first: what's cancelled keeps no colour that was only looked at
            PaintWindow.Close(s.Player);
            DeleteQuestion.Close(s.Player);
            FurnitureWindow.Close(s.Player);
            if (s.Pick != null) EndPick(s);
            PutBack(s);
            s.Next = null;
            s.DeleteNext = null;
            s.Wanted = null;
            s.MenuAt = null;
            if (s.Taking) CancelTake(s);
            if (s.Held != null) Cancel(s);
            s.LetGo = Time.unscaledTime;   // the press that closes that window mustn't leave
            ModWorldObjects.Highlight(s.Player, null);
            ModHints.Clear(Plugin.Instance, s.Player);
            MarkerShow.Hide(s.Player);
        }

        // The held piece goes back first, then the camera.
        private static void Leave(Session s)
        {
            try
            {
                ColourWindow.Close(s.Player);   // first: what's cancelled keeps no colour that was only looked at
                DeleteQuestion.Close(s.Player);
                FurnitureWindow.Close(s.Player);
                s.DeleteNext = null;
                PaintMode.Leave(s);
                PutBack(s);
                Cancel(s);
            }
            finally { s.Camera.Stop(); }   // nobody goes on building because putting something back failed
        }

        // Their own character stands idle while they build. Anyone else's is never moved.
        internal static bool Idle(ModPlayer p) => p != null && Sessions.ContainsKey(p);

        /// <summary>Who carries the thing while building; null for none.</summary>
        internal static ModPlayer CarrierOf(ModWorldObject o) =>
            Sessions.Values.FirstOrDefault(s => s.Held == o && s.Held != null)?.Player;

        /// <summary>
        /// Undo or redo for a player who builds. With something in the hands the first press only puts it back, unless it
        /// came by itself after a put-down: then the same press undoes that put-down. Returns what was said of it; null when
        /// nothing was undone.
        /// </summary>
        internal static string TakeBack(Session s, bool undo)
        {
            s.Next = null;   // the one that was waiting for A to be let go doesn't come
            s.DeleteNext = null;
            s.JustPut = null;
            if (s.Held != null || s.Taking)
            {
                bool byItself = s.Held != null ? s.CameByItself : s.AgainComing;
                CancelTake(s);
                if (s.Held != null) Cancel(s);
                s.LetGo = Time.unscaledTime;
                if (!byItself || !undo) return null;
            }
            string said = undo ? Overlay.Undo(s.Player, Idle) : Overlay.Redo(s.Player, Idle);
            if (said == null) ModNotify.Show(Plugin.Instance, s.Player, ModNotifyPlace.Feed, undo ? NoUndoLine : NoRedoLine);
            else if (said.StartsWith("Undone: ", StringComparison.Ordinal) || said.StartsWith("Redone: ", StringComparison.Ordinal))
                ModNotify.Show(Plugin.Instance, s.Player, ModNotifyPlace.Feed, said);
            else if (said.Length > 0) Say(s.Player, said);   // empty: it comes in the feed when the game has brought it
            return said;
        }

        private static string InTheWay(Session s)
        {
            var who = s.Held.BlockedBy;
            return who == null ? BlockedLine : who.Equals(s.Player) ? OwnLine : who.Name + OtherLine;
        }

        private static void Cancel(Session s)
        {
            ShowHeld(s);
            // Before it goes back where it was: the turn and size it had in the hand.
            if (s.Held != null && s.Held.IsValid)
                Again.Keep(s.Player, Again.Leaving(s, s.Held, s.Held.GameObject.transform.rotation, false, s.Slots.OwnSize));
            if (s.Held != null && s.Held.IsValid) Snapping.Restore(s);
            var held = s.Held;
            s.Held = null;
            s.Slots.Forget();
            SeeReplaced(s);
            Snapping.Changed();
            if (held == null || !held.IsValid) return;
            // Solid again at once, whatever stands there: the toolkit moves players clear.
            ModWorldObjects.PutBackAll(new[] { held });
            // A new piece that was never put down has nowhere to go back to; one in the file is left alone. A shape is
            // IsSpawned too, and goes by the same rule.
            if (held.IsSpawned) Overlay.Discard(held);
        }

        // Called once, by the camera, however it ends.
        private static void Ended(Session s, ModFlyEnd why)
        {
            Ends++;
            LastEnd = why;
            Sessions.Remove(s.Player);
            Overlay.ShowSpawns(Sessions.Count > 0 || Pending.Count > 0);
            if (why != ModFlyEnd.WorldUnloaded && s.Held != null && !s.Held.IsValid) Say(s.Player, GoneLine);
            ColourWindow.Close(s.Player);
            if (s.Pick != null) EndPick(s);
            s.DeleteNext = null;
            DeleteQuestion.Close(s.Player);
            FurnitureWindow.Close(s.Player);
            PaintMode.Leave(s);
            PutBack(s);
            Cancel(s);
            if (why == ModFlyEnd.WorldUnloaded) Again.Forget();
            ModWorldObjects.Highlight(s.Player, null);
            ModHints.Clear(Plugin.Instance, s.Player);
            MarkerShow.Hide(s.Player);
        }

        private static void Step(Session s)
        {
            var camera = s.Camera;
            // A frame after it was asked for: the press that asked would open the menu's search too.
            if (s.MenuAt is int asked && Time.frameCount > asked)
            {
                s.MenuAt = null;
                BuildMenu.Open(s.Player);
            }
            if (s.Held != null && !s.Held.IsValid)
            {
                s.Held = null;
                Say(s.Player, GoneLine);
            }
            if (s.Held != null && !s.Held.IsHeld) s.Held = null;   // put down or put back by something else
            if (s.Painting) { PaintMode.Step(s); return; }
            if (s.Pick != null)
            {
                PickStep(s);
                return;
            }
            if (s.DeleteNext != null && DeleteWaits(s)) return;
            s.Event = s.Press.Step(camera.HeldFor(ModFlyButton.Use), camera.ReleasedAfter(ModFlyButton.Use));
            if (s.Next != null || s.JustPut != null) ComeNext(s);
            if (FineTune.Step(s) || BuildingHand.Step(s)) return;
            // Under a piece's window the buttons are the window's.
            if (FurnitureWindow.IsOpen(s.Player))
            {
                if (camera.AtRange) Say(s.Player, LeashLine);
                if (FurnitureWindow.Outline(s.Player) is List<ModWorldObject> whole) ModWorldObjects.Highlight(s.Player, whole, null);
                else Linking.Show(s, s.Pointed != null && s.Pointed.IsValid ? s.Pointed : null, null, null, null);
                ModHints.Clear(Plugin.Instance, s.Player);
                MarkerShow.Hide(s.Player);
                return;
            }
            if (Linking.Step(s)) return;
            // Under the colour window the thing hangs still and the buttons are the window's.
            bool colouring = ColourWindow.IsOpen(s.Player);
            if (!BuildMenu.IsOpen(s.Player) && !colouring)
            {
                if (camera.Pressed(ModFlyButton.Undo)) TakeBack(s, true);
                else if (camera.Pressed(ModFlyButton.Redo)) TakeBack(s, false);
            }
            ModWorldObject pointed = null;
            if (s.Held == null)
            {
                // A second press right after the first one would leave, or pick the same piece up again.
                bool soon = Presses.TooSoon(s.LetGo, Time.unscaledTime);
                // Back stops what's on its way; with nothing coming, it leaves.
                if ((s.Taking || s.Next != null) && (camera.Pressed(ModFlyButton.Back) || !s.Press.On && camera.Pressed(ModFlyButton.Delete)))
                {
                    CancelTake(s);
                    s.LetGo = Time.unscaledTime;
                }
                else if (!soon && camera.Pressed(ModFlyButton.Back)) { camera.Stop(); return; }
                // Under the Build menu nothing is pointed at: looking costs time, and the hints would sit under the window.
                if (BuildMenu.IsOpen(s.Player))
                {
                    if (camera.AtRange) Say(s.Player, LeashLine);
                    ModWorldObjects.Highlight(s.Player, null);
                    ModHints.Clear(Plugin.Instance, s.Player);
                    MarkerShow.Hide(s.Player);
                    return;
                }
                pointed = s.Pointed = PointedAt(s);
                // A tree is cut loose as soon as it's pointed at, so it's usually ready by the press.
                if (pointed != null && pointed.IsScenery && !pointed.IsReady && !pointed.CantPrepare) pointed.Prepare();
                // While a new piece is on its way, the other buttons do nothing.
                if (!s.Taking && s.Next == null) EmptyHanded(s, pointed, soon);
            }
            else if (!colouring && camera.Pressed(ModFlyButton.Back))
            {
                if (!Snapping.EndPress(s)) Cancel(s);
                s.LetGo = Time.unscaledTime;
            }
            else if (!colouring && !s.Press.On && camera.Pressed(ModFlyButton.Delete)) DeleteHeld(s);
            else Carry(s);
            if (camera.AtRange) Say(s.Player, LeashLine);
            // Also right after the press that opened it: an outline or hints would be over the colour.
            if (ColourWindow.IsOpen(s.Player))
            {
                ModWorldObjects.Highlight(s.Player, null);
                ModHints.Clear(Plugin.Instance, s.Player);
                MarkerShow.Hide(s.Player);
                return;
            }

            var shown = s.Held ?? pointed;
            var slots = s.Held != null ? s.Slots : null;
            Linking.Show(s, shown, null, null, slots?.Band, slots != null && slots.Band == Snapping.Refused);
            MarkerShow.Draw(s);
            ModHints.Set(Plugin.Instance, s.Player, slots?.Why ?? (s.Held != null && Overlay.IsMarkerPiece(s.Held) ? MarkerLine(s.Held)
                    : shown != null ? Overlay.TitleOf(shown) : ""),
                s.Held != null ? Offered(slots.Hints ?? HeldHints(s), slots.Band == Snapping.Refused)
                    : Again.Hints(s.Player, pointed == null ? EmptyHints : Pointing(s, pointed)), true);
        }

        private static readonly Dictionary<ModHint[], ModHint[]> WithoutPut = new Dictionary<ModHint[], ModHint[]>();

        internal static ModHint[] Offered(ModHint[] hints, bool refused) =>
            HandRules.Offered(hints, h => h.Button == ModFlyButton.Use, refused, WithoutPut);

        // What the slot shown would replace isn't seen while the new part hangs there, else it shows through it.
        private static void SeeReplaced(Session s)
        {
            var over = s.Held != null ? s.Slots.Over : null;
            if (over == s.GoneFor && !s.GoneAgain) return;
            s.GoneAgain = false;
            s.Gone.Restore(r => r != null, (r, on) => r.enabled = on);
            // What that showed again, another player aiming at it had found hidden and not noted: theirs are hidden anew.
            if (over != s.GoneFor && s.GoneFor != null)
                foreach (var other in Sessions.Values)
                    if (other != s && other.GoneFor != null) other.GoneAgain = true;
            s.GoneFor = over;
            if (over == null) return;
            foreach (string id in HandRules.Replaced(over.Taken, over.Replaces, over.Wall, null))
                if (Overlay.BuiltShape(id) is ModWorldObject o && o.IsValid && o != s.Held)
                    s.Gone.Hide(o.GameObject.GetComponentsInChildren<Renderer>(true), r => r.enabled, (r, on) => r.enabled = on);
        }

        private static ModHint[] HeldHints(Session s) =>
            s.Level != null ? s.Colourable ? s.Tunable ? TunedLevelHints : LevelHints : s.Tunable ? TunedPlainLevelHints : PlainLevelHints
            : s.Colourable ? s.Tunable ? TunedHoldingHints : HoldingHints : s.Tunable ? TunedPlainHints : PlainHoldingHints;

        /// <summary>The held thing's hints without raise and lower.</summary>
        internal static ModHint[] FlatHints(Session s) =>
            s.Colourable ? s.Tunable ? TunedLevelHints : LevelHints : s.Tunable ? TunedPlainLevelHints : PlainLevelHints;

        private static ModHint[] Pointing(Session s, ModWorldObject pointed)
        {
            bool copy = CopyOf(s, pointed) != null;
            return Locked(pointed) ? copy ? LockedCopyHints : LockedHints : copy ? PointingCopyHints : PointingHints;
        }

        // Worked out once for each thing pointed at, not every frame.
        private static string CopyOf(Session s, ModWorldObject o)
        {
            if (s.CopyFor != o)
            {
                s.CopyFor = o;
                s.Copy = Overlay.CopyKey(o);
            }
            return s.Copy;
        }

        // Use picks up, X changes the piece, R, the middle mouse button or RB copies it, Z or LB gives the last thing again, Y opens
        // the Build menu.
        private static void EmptyHanded(Session s, ModWorldObject pointed, bool soon)
        {
            var camera = s.Camera;
            if (!soon && pointed != null && camera.Pressed(ModFlyButton.Use))
            {
                var why = Overlay.WhyLocked(pointed);
                if (why != null) Say(s.Player, why);
                else if (pointed.IsReady) PickUp(s, pointed);
                else
                {
                    s.Wanted = pointed;
                    s.WantedAt = Time.unscaledTime;
                }
            }
            else if (pointed != null && camera.Pressed(ModFlyButton.Extra1))
            {
                var why = Overlay.WhyLocked(pointed);
                if (why != null) Say(s.Player, why);
                else FurnitureWindow.Open(s.Player, pointed);
            }
            else if (!soon && pointed != null && !s.Press.On && camera.Pressed(ModFlyButton.Delete))
            {
                s.Wanted = null;
                DeleteThing(s, pointed);
            }
            // Not the wheel, which counts as a press of the turn button too.
            else if (pointed != null && AgainRules.Button(camera.Pressed(ModFlyButton.TurnRight), camera.Wheeled(ModFlyButton.TurnRight)))
            {
                if (Copy(s, pointed))
                {
                    s.TurnWaits = true;
                    return;
                }
            }
            else if (pointed != null && Again.Clicked(s))
            {
                if (Copy(s, pointed)) return;
            }
            else if (Again.Asked(s, out bool button))
            {
                var last = Again.Of(s.Player);
                s.Wanted = null;
                s.LeftWaits = button;
                TakeKey(s, last.Key, last.Colour, last.Colour2, last.Size, false, last.Hole, Again.Turn(last.Key, last.Yaw), last.Back, last.Light, last.Brightness);
                HandOn(s, last.Marker);
                return;
            }
            else if (MenuKeys.Pressed(camera)) s.MenuAt = Time.frameCount;
            var wanted = s.Wanted;
            if (wanted != null && (!wanted.IsValid || wanted.CantPrepare || Time.unscaledTime - s.WantedAt > WantedFor)) s.Wanted = null;
            else if (wanted != null && wanted.IsReady && wanted == pointed && s.Held == null)
            {
                s.Wanted = null;
                if (Overlay.WhyLocked(wanted) == null) PickUp(s, wanted);
            }
        }

        // A new one of what's pointed at, in its colours and size and turned as it is; false when there's none to be had.
        private static bool Copy(Session s, ModWorldObject pointed)
        {
            var key = CopyOf(s, pointed);
            if (key == null)
            {
                Say(s.Player, CopyLine);
                return false;
            }
            var look = Overlay.LookOf(pointed);
            TakeKey(s, key, look.Colour, look.Colour2, Overlay.ShapeSize(pointed), false, Overlay.ShapeHole(pointed),
                Again.Turn(key, Again.YawOf(pointed)), look.Back, look.LightColour, look.Brightness);
            HandOn(s, Overlay.MarkerTemplate(pointed));
            return true;
        }

        // X on what is pointed at. What was in the hand comes here once it's back in its place.
        private static void DeleteThing(Session s, ModWorldObject o)
        {
            if (Overlay.WhyLocked(o) is string why) Say(s.Player, why);
            else if (o.IsInUse) Say(s.Player, InUseLine);
            else if (o.IsScenery && !o.IsReady) Say(s.Player, NotYetTuneLine);
            else FurnitureWindow.Delete(s.Player, o, null);
        }

        // X with a thing in the hand: a new one is simply gone; a picked up one goes back first and is deleted from there.
        private static void DeleteHeld(Session s)
        {
            bool made = s.New;
            var held = s.Held;
            string id = Overlay.IdFor(held);   // Restore may put another object in its place
            Cancel(s);
            s.LetGo = Time.unscaledTime;
            if (!made) DeleteSoon(s, id != null ? Overlay.BuiltShape(id) ?? held : held, false);
        }

        /// <summary>Deleted as soon as it's back in its place; with <paramref name="whole"/>, the building it's in is asked about.</summary>
        internal static void DeleteSoon(Session s, ModWorldObject o, bool whole)
        {
            s.DeleteNext = o;
            s.DeleteWhole = whole;
            s.DeleteAt = Time.unscaledTime;
        }

        // True while the thing to be deleted isn't back yet: nothing else is read then.
        private static bool DeleteWaits(Session s)
        {
            var o = s.DeleteNext;
            if (o.IsValid && o.IsHeld)
            {
                if (Time.unscaledTime - s.DeleteAt < DeleteWait) return true;
                s.DeleteNext = null;
                Say(s.Player, FailedDelete);
                return false;
            }
            s.DeleteNext = null;
            if (!o.IsValid) Say(s.Player, GoneLine);
            else if (s.DeleteWhole) FurnitureWindow.AskDelete(s.Player, null, o);
            else DeleteThing(s, o);
            return false;
        }

        /// <summary>A piece that's pointed at only to say why it can't be changed.</summary>
        internal static bool Locked(ModWorldObject o) => Overlay.WhyLocked(o) != null;

        // One that can be changed wins over a locked one in reach. What the rays find is kept, so each is cast once.
        private static ModWorldObject PointedAt(Session s)
        {
            s.FarPointed = null;
            return NearPointed(s) ?? (s.FarPointed = FarMarker(s));
        }

        // A marker or start place far off, up in the air perhaps: Change, Copy and Delete work on it.
        private static ModWorldObject FarMarker(Session s)
        {
            if (!Overlay.Markers().Any()) return null;
            var markers = new List<ModWorldObject>();
            var middles = new List<Vector3>();
            foreach (var rec in Overlay.Markers())
            {
                var live = Overlay.BuiltShape(rec.Id);
                if (live == null || !live.IsValid) continue;
                markers.Add(live);
                middles.Add(live.GameObject.transform.position + Vector3.up * (rec.Size != null && rec.Size.Length == 3 ? rec.Size[1] / 2f : 0f));
            }
            var aim = s.Camera.Aim;
            int found = MarkerHand.Far(middles, aim, middle => ModWorldObjects.Surface(new Ray(aim.origin, middle - aim.origin),
                Vector3.Distance(aim.origin, middle) - MarkerHand.SolidMargin, out _, out _));
            return found < 0 ? null : markers[found];
        }

        private static ModWorldObject NearPointed(Session s)
        {
            var thing = ThingAt(s);
            var ray = s.Camera.Aim;
            var bar = Overlay.MarkerBar(ray, MarkerHand.PickReach, out float barAt);
            var box = Overlay.MarkerBox(ray, MarkerHand.PickReach, out float boxAt);
            if (bar == null && box == null) return thing;
            float? solid = ModWorldObjects.Surface(ray, MarkerHand.PickReach, out var hit, out _) ? Vector3.Distance(ray.origin, hit) : (float?)null;
            var picked = MarkerHand.Pick(bar != null ? barAt : (float?)null, box != null ? boxAt : (float?)null, solid, thing != null);
            return picked == MarkerHand.Picked.Bar ? bar : picked == MarkerHand.Picked.Box ? box : thing;
        }

        private static ModWorldObject ThingAt(Session s)
        {
            var aim = s.Camera.Aim;
            var centre = ModWorldObjects.At(aim, Aim.Range);
            if (centre != null && Overlay.CanChange(centre)) return centre;
            var near = Aim.Around(aim).Select(ray => ModWorldObjects.At(ray, Aim.Range)).ToList();
            return Choose(s, near, Overlay.CanChange) ?? (centre != null && Locked(centre) ? centre : Choose(s, near, Locked));
        }

        // The first that fits of what's beside the view's centre; the same one as before when it's still among them.
        private static ModWorldObject Choose(Session s, List<ModWorldObject> near, Func<ModWorldObject, bool> accept)
        {
            ModWorldObject found = null;
            foreach (var o in near)
            {
                if (o == null || !accept(o)) continue;
                if (o == s.Pointed) return o;
                if (found == null) found = o;
            }
            return found;
        }

        internal static void PickUp(Session s, ModWorldObject o, bool asked = false)
        {
            s.Wanted = null;
            // It would jump to 20 m in front of the builder.
            if (o == s.FarPointed)
            {
                Say(s.Player, MarkerHand.TooFarToCarry(Again.UsesKeys(s.Player)));
                return;
            }
            if (o.IsInUse)
            {
                Say(s.Player, InUseLine);
                return;
            }
            // A wall with a thing on it that somebody has stays: the thing would be left in the air.
            if (Overlay.HungHeld(o, s.Player) is string hung)
            {
                Say(s.Player, hung);
                return;
            }
            if (!asked && BuildingHand.AskTile(s, o)) return;
            var t = o.GameObject.transform;
            Vector3 position = t.position;
            Quaternion rotation = t.rotation;
            float? level = Overlay.ShapeLevel(o);
            if (!o.Hold()) return;
            // A door picked up open is shut in the hand: how it is there counts, not how it stood. After the hold it may
            // be another object. A vehicle is carried from where it was.
            if (!o.IsVehicle)
            {
                t = o.GameObject.transform;
                (position, rotation) = (t.position, t.rotation);
            }
            Overlay.Grabbing(o);   // for undo: where it stood, shut
            // A standing thing keeps the turn it has: it never leans. A vehicle may, and is picked up level.
            Carried(s, o, position, rotation,
                o.IsVehicle ? Aim.Level(rotation) : o.IsStanding ? rotation : Upright(rotation, Overlay.UprightOf(o)));
            s.Level = level;
            s.Slots.Old = position;
        }

        // The piece is held: carry it from where it is.
        private static void Carried(Session s, ModWorldObject o, Vector3 position, Quaternion rotation, Quaternion picked)
        {
            s.Held = o;
            s.Colourable = Overlay.ColourParts(o) > 0;
            s.Tunable = !o.IsPlain || Overlay.CopyKey(o) != null || Overlay.NameOf(o) == Overlay.ShapeName(SpawnKey);
            s.Picked = picked;
            s.Shown = position;
            s.ShownRotation = rotation;
            s.Turn = 0f;
            s.Raise = 0f;
            s.Snap = 0f;
            s.Free = false;
            s.House = false;
            var box = Overlay.BoxFor(o);
            s.Big = o.IsStanding && Aim.IsBig(box);
            float height = 2f * Aim.Half(box, picked, Vector3.up);
            // An obstacle on its pipe may go as far into the ground as it is high.
            s.Lowest = !o.IsStanding ? Aim.MinRaise : Obstacle(o) ? -height : Aim.LowestRaise(height);
            string part = o.IsPlain ? Overlay.CopyKey(o) : null;
            if ((part == "steps" || part == "ramp") && Overlay.ShapeSize(o) is float[] size) s.Lowest = Aim.LowestFlight(size[1]);
            s.NewSpawn = false;
            s.Level = null;
            s.New = false;
            s.CameByItself = false;
            s.Slots.Took(o);
        }

        // A piece leaning far from the way the scene has it is stood up, by the shortest tilt, so it keeps its heading.
        private static Quaternion Upright(Quaternion rotation, Quaternion atRot)
        {
            Vector3 up = rotation * Quaternion.Inverse(atRot) * Vector3.up;
            return Vector3.Angle(up, Vector3.up) > Lean ? Quaternion.FromToRotation(up, Vector3.up) * rotation : rotation;
        }

        private static void Carry(Session s)
        {
            var camera = s.Camera;
            var held = s.Held;
            if (MenuKeys.Pressed(camera)) s.MenuAt = Time.frameCount;
            if (camera.Pressed(ModFlyButton.Extra1) && !ColourWindow.IsOpen(s.Player)) ColourWindow.Open(s.Player, held, null);
            bool waits = Presses.TurnBlocked(ref s.TurnWaits, camera.HeldFor(ModFlyButton.TurnRight), camera.Tapped(ModFlyButton.TurnRight));
            bool leftWaits = Presses.TurnBlocked(ref s.LeftWaits, camera.HeldFor(ModFlyButton.TurnLeft), camera.Tapped(ModFlyButton.TurnLeft));
            // A part that has slots goes into them; anything else, and some of those away from them, is carried as below.
            if (Snapping.Step(s, waits, leftWaits)) return;
            held = s.Held;   // in its own size again
            if (!leftWaits) Turning(s, ModFlyButton.TurnLeft, -1f);
            if (!waits) Turning(s, ModFlyButton.TurnRight, 1f);
            if (camera.Pressed(ModFlyButton.Raise)) Raise(s, 1);
            if (camera.Pressed(ModFlyButton.Lower)) Raise(s, -1);

            var rotation = Quaternion.AngleAxis(s.Turn, Vector3.up) * s.Picked;
            // What floats is carried on the water where the view meets it, and over land like anything else.
            if (Catalogue.Find(held.Origin.PrefabId)?.Floats == true)
                s.Level = Aim.Water(camera.Aim, point => Overlay.FloatLevel(held, point), ModWorldObjects.Surface);
            Vector3 position;
            bool marker = Overlay.IsMarkerPiece(held);
            bool hung = false;
            var onWall = rotation;
            if (marker) position = MarkerAt(s, held);
            else hung = Hang.At(s, held, out position, out onWall);
            if (marker) { }
            else if (hung) rotation = onWall;
            else if (s.Level is float level) position = Aim.Sea(camera.Aim, level);
            else if (!s.House && !s.Big)
            {
                position = Aim.Place(camera.Aim, held.LocalBox, rotation, s.Raise, !s.Free, ModWorldObjects.Surface, out s.Snap);
                rotation = Aim.Yaw(s.Snap) * rotation;
            }
            else if (s.House && StandHouse(s, held, rotation) is Vector3 stand) position = stand + Vector3.up * s.Raise;
            else if (s.Big && Aim.StandBox(camera.Aim, Aim.BigReach(Overlay.BoxFor(held)), Overlay.BoxFor(held), rotation, s.Raise,
                ModWorldObjects.Surface) is Vector3 big) position = big;
            else
            {
                if (camera.Pressed(ModFlyButton.Use)) Say(s.Player, NowhereLine);
                return;
            }
            Ease(s, position, rotation);

            // Put down where it's aimed, not where the easing has got to.
            if (ColourWindow.IsOpen(s.Player) || !camera.Pressed(ModFlyButton.Use)) return;
            // A double press would put the next one, which came by itself, into the one just put down.
            if (s.CameByItself && Presses.TooSoon(s.LetGo, Time.unscaledTime)) return;
            if (hung) Hang.Put(s, held, position, rotation);
            else Put(s, held, position, rotation);
        }

        // A marker needs no floor: on the water or the ground the view meets close by, else in the air in front.
        private static Vector3 MarkerAt(Session s, ModWorldObject held)
        {
            var aim = s.Camera.Aim;
            Vector3? solid = ModWorldObjects.Surface(aim, MarkerHand.SolidReach, out var hit, out _) ? hit : (Vector3?)null;
            var water = MarkerHand.Water(aim, solid, Overlay.WaterAt);
            var size = Overlay.ShapeSize(held);
            return MarkerHand.Place(aim, solid, water, Overlay.MenuKey(held) == Shapes.MarkerRing, size?[1] ?? 0f, s.Raise);
        }

        // "Island race 4, 62 m up, 180 m from number 3"
        private static string MarkerLine(ModWorldObject held)
        {
            var at = held.GameObject.transform.position;
            var (name, number) = Overlay.MarkerNamed(held);
            float? up = null;
            float height = Overlay.ShapeSize(held)?[1] ?? 0f;
            var down = MarkerHand.FloorFrom(at, Overlay.MenuKey(held) == Shapes.MarkerRing, height);
            if (ModWorldObjects.Surface(new Ray(down, Vector3.down), 600f, out var ground, out _))
            {
                float floor = Mathf.Max(ground.y, Overlay.WaterAt(ground) ?? ground.y);
                up = Mathf.Max(0f, at.y - floor);
            }
            var before = number is int n ? MarkerHand.Before(MarkerShow.Points(held), name, n) : null;
            float? from = before is MarkerHand.Point p ? Vector3.Distance(at + Vector3.up * height, p.At) : (float?)null;
            return MarkerHand.HandLine(Overlay.NameOf(held), name, number, up, before?.Number, from);
        }

        /// <summary>The held thing goes a step towards where it's wanted.</summary>
        internal static void Ease(Session s, Vector3 position, Quaternion rotation)
        {
            var held = s.Held;
            float eased = Mathf.Clamp01(Time.deltaTime / EaseTime);
            var next = Vector3.Lerp(s.Shown, position, eased);
            var nextRotation = Quaternion.Slerp(s.ShownRotation, rotation, eased);
            bool home = held.MoveHeld(next, nextRotation);
            // Picked up outside its square, the eased steps would never get in: go straight there.
            if (!home && held.MoveHeld(position, rotation))
            {
                next = position;
                nextRotation = rotation;
                home = true;
            }
            if (home)
            {
                s.Shown = next;
                s.ShownRotation = nextRotation;
            }
            else Say(s.Player, held.IsSpawned ? NowhereLine : HomeLine);
        }

        /// <summary>A on a thing that isn't going into a slot: put it down there, or say why not.</summary>
        internal static void Put(Session s, ModWorldObject held, Vector3 position, Quaternion rotation)
        {
            string wet = Overlay.SeaProblem(held, position, rotation) ?? Overlay.VehicleProblem(held, position, rotation);
            if (wet != null)
            {
                Say(s.Player, wet);
                return;
            }
            if (!Overlay.CanPutAt(held, position, rotation))
            {
                Say(s.Player, held.IsSpawned && Indoors(position) ? s.House ? HouseInteriorLine : InteriorLine : SpotLine);
                return;
            }
            string problem = Overlay.SpawnProblem(held, position, rotation);
            if (problem != null)
            {
                Say(s.Player, problem);
                return;
            }
            // A new one put down unraised: what comes after it is low again.
            if (s.New && Overlay.IsMarkerPiece(held)) s.MarkerRaise = s.Raise;
            s.Press.Start(HoldA.WindowLimit);
            var leaving = Again.Leaving(s, held, rotation, true);
            Overlay.Move(held, position, rotation, result =>
            {
                if (result == ModRespawnResult.Done)
                {
                    if (leaving != null && held.IsValid) leaving.Marker = Overlay.MarkerTemplate(held);
                    Again.Keep(s.Player, leaving);
                    if (held.IsValid && Overlay.StartWarning(held, position) is string drops) Say(s.Player, drops);
                    if (held.IsValid && !held.IsPlain && Overlay.TooManyObstacles(held.Origin.PrefabId) is string many) Say(s.Player, many);
                    if (s.NewSpawn && s.Player.IsValid) ModNotify.Show(Plugin.Instance, s.Player, ModNotifyPlace.Feed, SpawnPutLine);
                    s.NewSpawn = false;
                    bool mine = s.Held == held || s.Held == null && !s.Taking;
                    HasPut(s, mine ? NextOf(s, held) : null, mine ? held : null);
                }
                else if (result != ModRespawnResult.Blocked) Say(s.Player, FailedLine);
                else Say(s.Player, held.MoveHeld(position, rotation) ? InTheWay(s) : held.IsSpawned ? NowhereLine : HomeLine);   // refused: outside its square
            }, Idle, s.Player);
        }

        /// <summary>
        /// The same as what's held, to come after it's put down; null when nothing does. A kit is gone by then, split into
        /// its parts: there's no key for it, as for the spawn point.
        /// </summary>
        internal static Next NextOf(Session s, ModWorldObject held)
        {
            string again = s.New && !NoAgain ? Overlay.CopyKey(held) : null;
            if (again == null) return null;
            var look = Overlay.HandLook(s.Player, held);
            var next = new Next { Key = again, Colour = look.Colour, Colour2 = look.Colour2, Back = look.Back, Size = Overlay.ShapeSize(held), Hole = Overlay.ShapeHole(held),
                Light = look.LightColour, Brightness = look.Brightness };
            next.Marker = Overlay.MarkerTemplate(held);
            return next;
        }

        /// <summary>What was held is down.</summary>
        internal static void HasPut(Session s, Next next, ModWorldObject put)
        {
            s.Held = null;
            s.LetGo = Time.unscaledTime;
            s.Slots.Forget();
            Snapping.Changed();
            s.Next = next;
            s.JustPut = put;
            // It may have come late, after A was let go.
            if (!s.Press.On) ComeNext(s);
        }

        // Once A is let go; while it's held, or while what was put down is fine tuned, the next one waits.
        private static void ComeNext(Session s)
        {
            if (s.Press.On)
            {
                if (s.Event != HoldEvent.Long || HeldLong == null || s.JustPut == null) return;
                var put = s.JustPut;
                s.JustPut = null;
                if (put.IsValid && HeldLong(s.Player, put)) s.Press.Stop();
                return;
            }
            s.JustPut = null;
            var next = s.Next;
            // After its window or fine tuning, only once that press is over: B would cancel the new one at once.
            if (next == null || s.Fine.Busy || s.Building.Busy || s.Camera.Pressed(ModFlyButton.Back) || s.Camera.HeldFor(ModFlyButton.Back) > 0f) return;
            s.Next = null;
            if (s.Held != null || !Overlay.CanEdit || !Sessions.TryGetValue(s.Player, out var now) || now != s || !s.Camera.Active) return;
            s.LetGo = Time.unscaledTime;
            TakeKey(s, next.Key, next.Colour, next.Colour2, next.Size, true, next.Hole, null, next.Back, next.Light, next.Brightness);
            HandOn(s, next.Marker);
        }

        internal static bool Indoors(Vector3 position) =>
            (ModWorld.SceneBelow(position) ?? "").StartsWith("WobblyIsland_Special_", StringComparison.Ordinal);

        private static bool Obstacle(ModWorldObject o) =>
            o != null && !o.IsPlain && Catalogue.Find(o.Origin.PrefabId)?.Obstacle == true;

        internal static void Raise(Session s, int step)
        {
            if (Overlay.IsMarkerPiece(s.Held)) s.Raise = s.MarkerRaise = Aim.RaisedMarker(s.Raise, step);
            else if (Obstacle(s.Held)) s.Raise = Aim.RaisedObstacle(s.Raise, step, s.Lowest);
            else s.Raise = Aim.Raised(s.Raise, step, s.Lowest);
            s.CameByItself = false;
        }

        // Tap: an eighth turn, and walls straighten it again. Hold, or the wheel: exactly as the player turns it.
        internal static void Turning(Session s, ModFlyButton button, float way)
        {
            float by = 0f;
            bool free = true;
            if (s.Camera.Tapped(button)) { by = TapStep; free = false; }
            else if (s.Camera.HeldFor(button) > SpinAfter) by = SpinSpeed * Time.deltaTime;
            else if (s.Camera.Wheeled(button)) by = s.Camera.WheelFine ? Aim.FineStep : Aim.WheelStep;
            if (by == 0f) return;
            s.CameByItself = false;
            s.Turn += s.Snap + way * by;   // from what's shown, the wall's straightening included
            s.Snap = 0f;
            s.Free = free;
        }

        internal static void Say(ModPlayer player, string text)
        {
            if (text == null || player == null || !player.IsValid) return;
            string key = player.LocalIndex + text;
            float now = Time.realtimeSinceStartup;
            if (Said.TryGetValue(key, out float at) && now - at < MessageSeconds) return;
            Said[key] = now;
            ModNotify.Show(Plugin.Instance, player, ModNotifyPlace.UpperCenter, text, new ModNotifyOptions { Seconds = MessageSeconds });
        }
    }
}
