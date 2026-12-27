// A whole building in one player's hand: aiming, turning, lifting, red where it can't go, and the question a floor with
// walls on it asks. MapOverlay holds the members and puts them down (BuildingMove.cs); this only says what each press means.
using System;
using System.Collections.Generic;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    internal static class BuildingHand
    {
        internal const string Title = "Your building", ComesAlong = "Your furniture comes along.";
        internal const string AskTitle = "Walls stand on this.";
        internal const string MoveAll = "Move the whole building", OnlyTile = "Only this tile", CancelAnswer = "Cancel";

        private const int Unanswered = -1, MoveChoice = 0, TileChoice = 1, CancelChoice = 2;

        /// <summary>One player's building.</summary>
        internal sealed class State
        {
            internal ModWorldObject Want;   // asked for from a window: it starts once the buttons are up
            internal ModWorldObject Tile;   // the floor that was pressed on, while "Walls stand on this." waits
            internal int Answer = Unanswered;
            internal ModPrompt Question;
            internal BuildingMove Move;
            internal ModWorldObject From;   // the part the building was asked from
            internal readonly List<ModWorldObject> Members = new List<ModWorldObject>();
            internal readonly List<Slot> WasHere = new List<Slot>();
            internal Vector3 Middle;   // of the footprint, from the anchor, at the start
            internal Vector2 Half;
            internal float Yaw, Top;   // the anchor's heading, and the floors' height

            internal bool Busy => Want != null || Tile != null || Move != null;
        }

        private static readonly Color Free = new Color(0.35f, 0.9f, 0.3f), Refused = new Color(0.95f, 0.25f, 0.2f);

        private static readonly ModHint[] Hints =
        {
            new ModHint(ModFlyButton.Use, "Put down"), new ModHint(ModFlyButton.TurnLeft, ""), new ModHint(ModFlyButton.TurnRight, "Turn"), BuildMode.T,
            new ModHint(ModFlyButton.Raise, ""), new ModHint(ModFlyButton.Lower, "Raise, lower"), new ModHint(ModFlyButton.Back, "Put it back"), BuildMode.D,
        };

        /// <summary>From the X window: the building that <paramref name="o"/> is in, once that press is over.</summary>
        internal static void Ask(ModPlayer player, ModWorldObject o)
        {
            var s = BuildMode.SessionOf(player);
            if (s == null || s.Building.Busy || s.Fine.Busy) return;
            s.Building.Want = o;
        }

        /// <summary>A floor with walls on it is about to be picked up: true when the question is asked instead.</summary>
        internal static bool AskTile(BuildMode.Session s, ModWorldObject o)
        {
            if (!o.IsPlain || Overlay.CopyKey(o) != "floor") return false;
            var size = Overlay.ShapeSize(o);
            if (size == null || size[1] < BuildSizes.FoundationMin || Overlay.TuneAllows(o).Why != Tuning.WallsOnIt) return false;
            var state = s.Building;
            state.Tile = o;
            state.Answer = Unanswered;
            state.Question = ModNotify.Prompt(Plugin.Instance, s.Player, AskTitle, "", new[] { MoveAll, OnlyTile, CancelAnswer }, answer =>
            {
                if (state.Tile == o) state.Answer = answer.How == ModPromptEnd.Chosen ? answer.Choice : CancelChoice;
            }, new ModPromptOptions { BackChoice = CancelChoice });
            return true;
        }

        /// <summary>One frame; false when this player has no building in hand and none is being asked about.</summary>
        internal static bool Step(BuildMode.Session s)
        {
            var state = s.Building;
            if (!state.Busy) return false;
            var camera = s.Camera;
            if (camera.AtRange) BuildMode.Say(s.Player, BuildMode.LeashLine);
            if (state.Move != null) Carry(s);
            else if (state.Want != null)
            {
                if (!BuildMode.ButtonsUp(camera)) return true;
                var o = state.Want;
                state.Want = null;
                Begin(s, o);
            }
            else Answered(s);
            return true;
        }

        // Under the question the buttons are its own; the answer is acted on once they are up.
        private static void Answered(BuildMode.Session s)
        {
            var state = s.Building;
            var tile = state.Tile;
            if (tile.IsValid) ModWorldObjects.Highlight(s.Player, tile);
            ModHints.Clear(Plugin.Instance, s.Player);
            if (state.Answer == Unanswered || !BuildMode.ButtonsUp(s.Camera)) return;
            state.Tile = null;
            state.Question = null;
            BuildMode.Settle(s.Player);
            if (state.Answer == CancelChoice) return;
            if (!tile.IsValid) BuildMode.Say(s.Player, BuildMode.GoneLine);
            else if (state.Answer == MoveChoice) Begin(s, tile);
            else if (state.Answer == TileChoice) BuildMode.PickUp(s, tile, true);
        }

        private static void Begin(BuildMode.Session s, ModWorldObject o)
        {
            var state = s.Building;
            if (!o.IsValid) { BuildMode.Say(s.Player, BuildMode.GoneLine); return; }
            var info = Overlay.BuildingOf(o);
            string why = null;
            var move = info == null ? null : BuildingMove.Begin(info, s.Player, out why, justAsked: true);
            if (move == null)
            {
                BuildMode.Say(s.Player, why ?? BuildMode.CantLine);
                return;
            }
            state.Move = move;
            state.From = o;
            Overlay.LiveMembers(info, state.Members);
            Measure(state, info.Anchor);
            s.Turn = s.Snap = s.Raise = 0f;
            s.Lowest = Aim.MinRaise;   // else what was carried last says how far down it goes
            s.Free = false;
            if (info.Things.Count > 0) BuildMode.Say(s.Player, ComesAlong);
            Snapping.Changed();   // its slots are free while it's away
        }

        // The footprint of the foundations, seen from the anchor and turned with it.
        private static void Measure(State state, string anchor)
        {
            var move = state.Move;
            var from = Quaternion.identity;
            foreach (var m in move.Members)
                if (m.Id == anchor) from = m.FromRot;
            state.Yaw = Heading(from);
            var back = Aim.Yaw(-state.Yaw);
            var tiles = new List<BuildingRules.Tile>();
            state.WasHere.Clear();
            float top = float.MinValue;
            foreach (var m in move.Members)
            {
                if (m.Size == null) continue;
                var at = back * (m.From - move.From);
                tiles.Add(new BuildingRules.Tile
                {
                    X = at.x, Z = at.z, Yaw = Heading(m.FromRot) - state.Yaw, Width = m.Size[0], Depth = m.Size[2],
                });
                top = Math.Max(top, m.From.y);
                state.WasHere.Add(new Slot
                {
                    Kind = SlotKind.Foundation, Size = new[] { m.Size[0], 0f, m.Size[2] },
                    Pos = new[] { m.From.x, m.From.y, m.From.z }, Rot = new[] { m.FromRot.x, m.FromRot.y, m.FromRot.z, m.FromRot.w },
                });
            }
            // Upper floors only: as big as one tile round the anchor.
            if (tiles.Count == 0)
            {
                tiles.Add(new BuildingRules.Tile { Width = BuildSizes.Cell, Depth = BuildSizes.Cell });
                top = move.From.y;
            }
            BuildingRules.Footprint(tiles, out float x, out float z, out float halfX, out float halfZ);
            state.Middle = new Vector3(x, 0f, z);
            state.Half = new Vector2(halfX, halfZ);
            state.Top = top;
        }

        private static float Heading(Quaternion rotation)
        {
            var ahead = rotation * Vector3.forward;
            return Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
        }

        private static void Carry(BuildMode.Session s)
        {
            var state = s.Building;
            var move = state.Move;
            var camera = s.Camera;
            if (camera.Pressed(ModFlyButton.Back))
            {
                Drop(s);
                s.LetGo = Time.unscaledTime;
                return;
            }
            if (camera.Pressed(ModFlyButton.Delete))
            {
                var from = state.From;
                Drop(s);
                s.LetGo = Time.unscaledTime;
                BuildMode.DeleteSoon(s, from, true);
                return;
            }
            BuildMode.Turning(s, ModFlyButton.TurnLeft, -1f);
            BuildMode.Turning(s, ModFlyButton.TurnRight, 1f);
            if (camera.Pressed(ModFlyButton.Raise)) BuildMode.Raise(s, 1);
            if (camera.Pressed(ModFlyButton.Lower)) BuildMode.Raise(s, -1);

            float reach = Mathf.Clamp(state.Half.magnitude + 10f, Aim.KitReach, Aim.FarthestReach);
            var stand = Aim.Stand(camera.Aim, reach, state.Half, state.Yaw + s.Turn, Aim.FloorLift, ModWorldObjects.Surface);
            if (stand is Vector3 at)
            {
                var anchor = at - Aim.Yaw(s.Turn) * (Aim.Yaw(state.Yaw) * state.Middle);
                anchor.y = at.y + (move.From.y - state.Top) + s.Raise;
                move.MoveTo(anchor, s.Turn);
            }
            string problem = stand == null ? BuildMode.NowhereLine : move.Problem();
            string note = stand == null ? null : move.Note;
            if (camera.Pressed(ModFlyButton.Use))
            {
                string no = stand == null ? problem : move.PutDown(BuildMode.Idle);
                if (no == null)
                {
                    state.Move = null;
                    End(s);
                    s.LetGo = Time.unscaledTime;
                    if (move.FixesLoose) BuildMode.Say(s.Player, FineTune.PhysicsLine);
                    return;
                }
                BuildMode.Say(s.Player, HandRules.Banner(problem, no));
            }
            SlotLines.Draw(s.Player, state.WasHere);
            ModWorldObjects.Highlight(s.Player, state.Members, problem != null ? Refused : note != null ? Snapping.TakesPlace : Free);
            ModHints.Set(Plugin.Instance, s.Player, problem ?? note ?? Title, BuildMode.Offered(Hints, problem != null), false);
        }

        private static void End(BuildMode.Session s)
        {
            s.Building.Members.Clear();
            s.Building.WasHere.Clear();
            s.Turn = s.Raise = 0f;
            ModWorldObjects.Highlight(s.Player, null);
            Snapping.Changed();
        }

        /// <summary>A building in the hand goes back, and the question and what was waiting go.</summary>
        internal static void Drop(BuildMode.Session s)
        {
            var state = s.Building;
            state.Want = null;
            state.Tile = null;
            var question = state.Question;
            state.Question = null;
            question?.Close();
            var move = state.Move;
            state.Move = null;
            if (move == null) return;
            move.Cancel();
            End(s);
        }
    }
}
