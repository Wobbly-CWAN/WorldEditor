// A part that goes into slots, in one player's hand: where it snaps, what colour it is, the row of floors and the lines.
// MapOverlay says where the slots are and puts parts in; this turns the buttons into those calls.
using System;
using System.Collections.Generic;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    internal static class Snapping
    {
        private const float MapReach = 8f;   // where the map is made round when the view hits nothing
        private const float FacesUp = 0.7f;   // a hit whose normal points up this much is a floor or the ground
        private const float LinesMoved = 1f, RowReach = 40f;
        // How far down the wheel's order to look for places to draw, and how much wider than its wall a door's stroke is.
        private const int LinesAsked = 12;
        private const float DoorStroke = 0.16f;

        internal static readonly Color Free = new Color(0.35f, 0.9f, 0.3f), TakesPlace = new Color(1f, 0.85f, 0.15f),
            Refused = new Color(0.95f, 0.25f, 0.2f);

        /// <summary>Everything about one slot's place that costs something to ask.</summary>
        internal struct Answer
        {
            internal string Ground, Spot, Sea, Note;   // Note: said, and it can be put down all the same
            internal float Depth;
            internal int Steps;   // how far up the floor is as a step
            internal float Lift;   // how far the part goes over its slot, or under it
        }

        /// <summary>One player's hand.</summary>
        internal sealed class State
        {
            internal string Key;   // the held shape's, or the game's wall's, fence's or gate's; null for anything else
            internal bool Piece;   // the key is one of the game's: its size is its own, and Flip turns it round
            internal bool Flip;
            internal bool Round;   // a two-sided wall stands half round from the slot's own turn
            internal float[] OwnSize;   // as it was taken or picked up
            internal Vector3? Old;   // where a picked up part stood
            internal SlotPick Pick = new SlotPick();
            internal Sight Seen = Sight.None;   // what the view hit this frame
            internal HouseMap Map;
            internal Vector3 Middle;
            internal int Made;
            internal Slot Start;   // the floor's slot A was pressed on
            internal bool Rowing;
            internal Vector3 Towards;
            internal readonly List<Slot> Row = new List<Slot>();
            internal readonly List<Slot> Lines = new List<Slot>();   // drawn in full outline
            internal readonly List<SlotLines.Hint> Strokes = new List<SlotLines.Hint>();   // on the ground
            internal readonly List<Slot> Listed = new List<Slot>();   // the other places that have either
            internal Slot LinesFor;   // the place shown when they were made
            internal Vector3 LinesAt;
            internal bool LinesOld;
            internal readonly Dictionary<(int, int, int, int, SlotKind, int, int, int, bool), Answer> Answers = new Dictionary<(int, int, int, int, SlotKind, int, int, int, bool), Answer>();
            internal int StepUp;   // of the floor's slot shown, asked for with the raise buttons
            internal Slot StepSlot;
            internal float Lifted;   // over the place shown, asked for with the raise buttons
            internal float Stop = float.MinValue;   // the raise at which the ground stopped a loose floor
            internal bool Hung;   // it was on a wall the last frame
            internal float Roll, TurnSeen;   // degrees it's turned on the wall or ceiling, and the hand's turn then
            internal Vec? Shown;   // the point of a ceiling of ours it was at

            // What shows this frame; null when the part is carried as anything else is.
            internal Color? Band;
            internal string Why;
            internal string Note;   // shown when nothing refuses
            internal ModHint[] Hints;
            internal Slot Over;   // the slot shown, when something there would go
            internal readonly ModWorldObject[] One = new ModWorldObject[1];

            internal void Took(ModWorldObject o)
            {
                Key = o.IsPlain ? Overlay.CopyKey(o) : Overlay.PieceKey(o);
                Piece = !o.IsPlain && Key != null;
                Flip = false;
                OwnSize = Overlay.ShapeSize(o);
                Old = null;
                Forget();
                // A rolled poster picked up again keeps its roll.
                if (!o.IsPlain && Hanging.Find(o.Origin.PrefabId) is PieceSpec hanging)
                {
                    var r = o.GameObject.transform.rotation;
                    Roll = (float)Hanging.RollOf(hanging, new[] { r.x, r.y, r.z, r.w });
                }
                // A lamp picked up again keeps its turn.
                string key = o.IsPlain ? Key : o.Origin.PrefabId;
                var box = o.LocalBox;
                if (Hanging.FromCeiling(key) && Hanging.TopOf(key, new[] { box.center.x, box.center.y, box.center.z, box.size.x, box.size.y, box.size.z }) is HangTop top)
                {
                    var t = o.GameObject.transform;
                    Vector3 p = t.position;
                    var r = t.rotation;
                    Roll = (float)Hanging.TurnOf(Overlay.MapNear(p, HandRules.MapRadius, null), top, new[] { p.x, p.y, p.z }, new[] { r.x, r.y, r.z, r.w });
                }
                Changed();
            }

            /// <summary>Whose roof tile in the hand counts for the drawn roof; null: nobody's.</summary>
            private ModPlayer _tileOf;

            internal void Tile(ModPlayer by, ModWorldObject held, Slot slot, IReadOnlyList<Slot> row = null)
            {
                _tileOf = by;
                Overlay.RoofHand(by, held, slot, row);
            }

            /// <summary>Whose door in the hand has its doorway drawn; null: nobody's.</summary>
            private ModPlayer _doorOf;

            internal void Door(ModPlayer by, ModWorldObject held, Slot slot)
            {
                _doorOf = by;
                Overlay.DoorHand(by, held, slot);
            }

            // The press, the row and the map go; a new hand starts fresh.
            internal void Forget()
            {
                if (_tileOf != null) Overlay.RoofHandOver(_tileOf);
                _tileOf = null;
                if (_doorOf != null) Overlay.DoorHandOver(_doorOf);
                _doorOf = null;
                Pick = new SlotPick();
                Map = null;
                Start = null;
                Rowing = false;
                Stop = float.MinValue;
                Row.Clear();
                Lines.Clear();
                Strokes.Clear();
                Listed.Clear();
                LinesFor = null;
                Answers.Clear();
                Round = false;
                StepUp = 0;
                Flip = false;
                StepSlot = null;
                Lifted = 0f;
                Hung = false;
                Roll = 0f;
                Shown = null;
                Quiet();
            }

            internal void Quiet()
            {
                Band = null;
                Why = null;
                Note = null;
                Hints = null;
                Over = null;
            }
        }

        private static readonly ModHint[] FloorHints = Hints(true, true), PlainFloorHints = Hints(true, false);
        private static readonly ModHint[] PartHints = Hints(false, true), PlainPartHints = Hints(false, false);
        // A floor in a slot beside another can be made a step.
        private static readonly ModHint[] StepHints = Hints(true, true, true), PlainStepHints = Hints(true, false, true);
        // A floor against a wall on the ground: no plate, so no row.
        private static readonly ModHint[] WallFloorHints = Hints(false, true, true), PlainWallFloorHints = Hints(false, false, true);
        // One of the game's in its place: Raise and Lower turn it round.
        private static readonly ModHint[] TurnHints = Hints(false, true, true, "Turn round"), PlainTurnHints = Hints(false, false, true, "Turn round");
        // One of ours in a free place: Raise and Lower lift it.
        private static readonly ModHint[] LiftHints = Hints(false, true, true, "Up, down"), PlainLiftHints = Hints(false, false, true, "Up, down");
        private static readonly ModHint[] RowHints = { new ModHint(ModFlyButton.Use, "Put down"), new ModHint(ModFlyButton.Back, "Cancel") };

        private static ModHint[] Hints(bool floor, bool colour, bool step = false, string up = "Step up")
        {
            var hints = new List<ModHint> { new ModHint(ModFlyButton.Use, "Put down") };
            hints.Add(new ModHint(ModFlyButton.Use, floor ? "Hold: row" : BuildMode.HoldTune));
            hints.Add(new ModHint(ModFlyButton.TurnLeft, ""));
            hints.Add(new ModHint(ModFlyButton.TurnRight, "Next place"));
            // Two buttons for one text, so the keyboard shows Ctrl and the wheel.
            if (step)
            {
                hints.Add(new ModHint(ModFlyButton.Raise, ""));
                hints.Add(new ModHint(ModFlyButton.Lower, up));
            }
            hints.Add(new ModHint(ModFlyButton.Back, "Cancel"));
            hints.Add(BuildMode.D);
            if (colour) hints.Add(new ModHint(ModFlyButton.Extra1, "Colour"));
            hints.Add(new ModHint(MenuKeys.Open, MenuKeys.OpenText));
            hints.Add(new ModHint(ModFlyButton.Undo, ""));
            hints.Add(new ModHint(ModFlyButton.Redo, "Undo, redo"));
            return hints.ToArray();
        }

        private static int version, builtFrame = -1;

        /// <summary>The map file or somebody's hand has changed: every player's slots are out of date.</summary>
        internal static void Changed() => version++;

        /// <summary>B with a press or a row going: only that ends, the part stays in the hand.</summary>
        internal static bool EndPress(BuildMode.Session s)
        {
            if (s.Slots.Start == null) return false;
            StopPress(s);
            return true;
        }

        private static void StopPress(BuildMode.Session s)
        {
            s.Slots.Start = null;
            s.Slots.Rowing = false;
            s.Slots.Row.Clear();
            s.Slots.LinesOld = true;
            s.Press.Stop();
        }

        /// <summary>Before a picked up part is let go of: it goes back in its own size.</summary>
        internal static void Restore(BuildMode.Session s)
        {
            if (s.Held != null && !s.New && s.Slots.OwnSize != null) s.Held = Overlay.Resize(s.Held, s.Slots.OwnSize);
        }

        /// <summary>
        /// One frame of a held part. False when it's to be carried as anything else is: it has no slots, or none is in reach
        /// and it may stand anywhere.
        /// </summary>
        internal static bool Step(BuildMode.Session s, bool rightBlocked, bool leftBlocked)
        {
            var st = s.Slots;
            st.Quiet();
            var way = HandRules.WayOf(st.Key, st.Piece);
            if (way == LooseWay.NotAPart) return false;
            var camera = s.Camera;
            var aim = camera.Aim;
            bool solid = ModWorldObjects.Surface(aim, HandRules.MapRadius, out var hit, out var normal);
            Vector3 middle = solid ? hit : aim.origin + aim.direction * MapReach;
            st.Seen = solid ? SightOf(aim.origin, hit, normal) : Sight.None;
            if (MapFor(s, middle) == null) return true;   // it hangs still for this frame

            int step = st.Start != null || camera.WheelFine ? 0
                : HandRules.PlaceStep(camera.Pressed(ModFlyButton.TurnLeft), camera.Pressed(ModFlyButton.TurnRight) && !rightBlocked);
            Slot slot = st.Start ?? st.Pick.Pick(st.Map.For(st.Key, st.OwnSize), Floats(aim.origin), Floats(aim.direction), step, st.Seen);
            if (step != 0) st.LinesOld = true;
            bool colouring = ColourWindow.IsOpen(s.Player);
            if (slot != null)
            {
                if (step != 0) s.CameByItself = false;
                InSlot(s, slot, colouring);
            }
            else if (way != LooseWay.AsToday) Loose(s, way, rightBlocked, leftBlocked, colouring);
            else if (!colouring && st.OwnSize != null) s.Held = Overlay.Resize(s.Held, st.OwnSize);
            if (slot == null && st.Piece) st.Door(s.Player, s.Held, null);   // out of every place: no doorway round it
            if (st.Map != null) ShowLines(s, middle, slot);   // put down this frame: the map went with the hand
            return slot != null || way != LooseWay.AsToday;
        }

        /// <summary>The map round what's looked at, made again when it's out of date; null before this player's first one.</summary>
        internal static HouseMap MapFor(BuildMode.Session s, Vector3 middle)
        {
            var st = s.Slots;
            if (HandRules.Stale(st.Map != null, st.Start != null, st.Made, version, (middle - st.Middle).sqrMagnitude)
                && builtFrame != Time.frameCount)
            {
                builtFrame = Time.frameCount;   // one player's a frame: the others keep theirs until their turn
                st.Map = Overlay.MapNear(middle, HandRules.MapRadius, s.Player);
                st.Middle = middle;
                st.Made = version;
                st.Answers.Clear();
                st.LinesOld = true;
            }
            return st.Map;
        }

        /// <summary>A hit of the view from there as the picking of a place takes it.</summary>
        internal static Sight SightOf(Vector3 from, Vector3 hit, Vector3 normal) =>
            new Sight { Far = (hit - from).magnitude, X = hit.x, Y = hit.y, Z = hit.z, Flat = normal.y > FacesUp };

        private static float[] Floats(Vector3 v) => new[] { v.x, v.y, v.z };
        private static Vector3 At(float[] p) => new Vector3(p[0], p[1], p[2]);
        private static Quaternion Turned(float[] q) => new Quaternion(q[0], q[1], q[2], q[3]);

        private static float[] SizeIn(State st, Slot slot, Answer answer)
        {
            var size = (float[])slot.Size.Clone();
            if (slot.Kind == SlotKind.Foundation) size[1] = answer.Depth;
            else if (st.Key == "rail" && st.OwnSize != null) size[1] = st.OwnSize[1];   // a fence keeps its height
            else if (slot.Kind == SlotKind.Garden) Overlay.GardenSize(slot, st.Key, size);
            return size;
        }

        // What the ground says about a slot; it depends on what's held only by its kind. The tiles of a row are asked at the
        // first one's height, `settled`; else the floor is as far up as the player asked, or as the ground makes it.
        private static Answer Ground(State st, Slot slot, int? settled = null)
        {
            if (slot.Kind == SlotKind.Line) return Height(st, slot);
            if (slot.Kind != SlotKind.Foundation) return default;
            var key = Key(slot, null, settled ?? st.StepUp, settled != null);
            if (st.Answers.TryGetValue(key, out var answer)) return answer;
            answer.Steps = settled ?? st.StepUp;
            Bump bump;
            if (settled != null)
                answer.Ground = Overlay.GroundAt(At(slot.Pos), Turned(slot.Rot), slot.Size, answer.Steps * Overlay.StepHeight, out answer.Depth, out bump);
            else if (slot.Plate < 0)
                answer.Ground = Overlay.GroundWall(At(slot.Pos), Turned(slot.Rot), slot.Size, ref answer.Steps, out answer.Lift, out answer.Depth, out bump);
            else answer.Ground = Overlay.GroundStep(At(slot.Pos), Turned(slot.Rot), slot.Size, ref answer.Steps, out answer.Depth, out bump);
            if (settled != null || slot.Plate >= 0) answer.Lift = answer.Steps * Overlay.StepHeight;
            if (answer.Ground == null && bump.Over > 0f) answer.Note = Overlay.PokesThrough;
            st.Answers[key] = answer;
            return answer;
        }

        // A wall or fence in line with others goes by the ground under it.
        private static Answer Height(State st, Slot slot)
        {
            var key = Key(slot, null, 0, false);   // no box: what Ask keeps for this place has one
            if (st.Answers.TryGetValue(key, out var answer)) return answer;
            answer.Ground = Overlay.LineHeight(slot, st.Key == "wall.door" || st.Piece && Overlay.PieceOpens(st.Key), out float y, out answer.Note);
            answer.Lift = y - slot.Pos[1];
            st.Answers[key] = answer;
            return answer;
        }

        private static (int, int, int, int, SlotKind, int, int, int, bool) Key(Slot slot, float[] held, int steps, bool settled)
        {
            var (width, depth) = HandRules.BoxKey(held);
            return (Mathf.RoundToInt(slot.Pos[0] * 20f), Mathf.RoundToInt(slot.Pos[1] * 20f), Mathf.RoundToInt(slot.Pos[2] * 20f),
                Mathf.RoundToInt((float)slot.Yaw), slot.Kind, width, depth, steps, settled);
        }

        // Where the part goes in that slot: a step floor is over it, a wall on a slope may be under it.
        private static Vector3 Place(Slot slot, Answer a) => At(slot.Pos) + Vector3.up * a.Lift;

        // Where the held object goes: a shape at the slot's place, one of the game's by its own pivot.
        private static void Pose(State st, Slot slot, Vector3 at, out Vector3 pos, out Quaternion rot)
        {
            if (st.Piece) Overlay.PiecePose(st.Key, slot, at, st.Flip, out pos, out rot);
            else
            {
                pos = at;
                rot = Turned(slot.Rot);
                if (st.Round) rot = rot * Quaternion.Euler(0f, 180f, 0f);
            }
        }

        // The mission place and the sea are judged with the held part's box as it is now: resize it first.
        private static Answer Ask(BuildMode.Session s, Slot slot, int? settled = null)
        {
            var st = s.Slots;
            var key = Key(slot, Overlay.ShapeSize(s.Held), settled ?? st.StepUp, settled != null);
            if (st.Answers.TryGetValue(key, out var answer)) return answer;
            answer = Ground(st, slot, settled);
            bool was = st.Round;
            st.Round = WayRound(s, slot);   // this slot's way, not that of the one shown last
            Pose(st, slot, Place(slot, answer), out var pos, out var rot);
            st.Round = was;
            answer.Spot = Spot(s.Held, pos, rot);
            answer.Sea = Overlay.SeaProblem(s.Held, pos, rot);
            st.Answers[key] = answer;
            return answer;
        }

        private static string Spot(ModWorldObject held, Vector3 pos, Quaternion rot) =>
            Overlay.CanPutAt(held, pos, rot) ? null : held.IsSpawned && BuildMode.Indoors(pos) ? BuildMode.InteriorLine : BuildMode.SpotLine;

        private static string Reason(Slot slot, Answer a) => HandRules.FirstReason(slot.Why, a.Ground, a.Spot, a.Sea);

        // Which way round a two-sided wall goes into the slot: the one nearer to how the hand holds it.
        private static bool WayRound(BuildMode.Session s, Slot slot) =>
            !s.Slots.Piece && Overlay.WayRound(s.Held, slot, Quaternion.AngleAxis(s.Turn, Vector3.up) * s.Picked);

        private static void InSlot(BuildMode.Session s, Slot slot, bool colouring)
        {
            var st = s.Slots;
            st.Round = WayRound(s, slot);
            var camera = s.Camera;
            bool samePlace = Slot.Same(slot, st.StepSlot);
            if (!samePlace)
            {
                if (st.Flip) st.Answers.Clear();
                st.Flip = false;
                st.StepUp = 0;
                st.StepSlot = slot;
            }
            var ground = Ground(st, slot);
            bool steps = slot.Kind == SlotKind.Foundation;
            if (steps && !colouring)
            {
                int by = camera.Pressed(ModFlyButton.Raise) ? 1 : camera.Pressed(ModFlyButton.Lower) ? -1 : 0;
                if (by != 0)
                {
                    int was = st.StepUp, showed = ground.Steps;
                    st.StepUp = HandRules.Stepped(showed, by, Overlay.MostSteps);
                    s.CameByItself = false;
                    ground = Ground(st, slot);
                    st.StepUp = HandRules.Kept(was, st.StepUp, showed, ground.Steps);
                }
            }
            bool turns = st.Piece && Overlay.PieceTurns(st.Key);
            if (turns && !colouring && (camera.Pressed(ModFlyButton.Raise) || camera.Pressed(ModFlyButton.Lower)))
            {
                st.Flip = !st.Flip;
                st.Answers.Clear();
                s.CameByItself = false;
                ground = Ground(st, slot);
            }
            bool lifts = HandRules.Lifts(st.Key, st.Piece, slot.Taken != null || slot.Replaces != null);
            int notch = !lifts || colouring ? 0 : camera.Pressed(ModFlyButton.Raise) ? 1 : camera.Pressed(ModFlyButton.Lower) ? -1 : 0;
            st.Lifted = HandRules.Lifted(st.Lifted, samePlace, lifts, notch);
            if (notch != 0) s.CameByItself = false;
            if (!colouring && !st.Piece) s.Held = Overlay.Resize(s.Held, SizeIn(st, slot, ground));
            var answer = Ask(s, slot);
            var up = Vector3.up * st.Lifted;
            if (st.Lifted != 0f)
            {
                // Off its place, the spot and the sea are asked where it is, each frame; the kept answers are the place's.
                Pose(st, slot, Place(slot, answer) + up, out var there, out var its);
                answer.Spot = Spot(s.Held, there, its);
                answer.Sea = Overlay.SeaProblem(s.Held, there, its);
            }
            string reason = Reason(slot, answer);
            var held = st.Start != null ? s.Event : HoldEvent.None;
            // A floor against a wall on the ground has no plate to go along; a roof tile needs none.
            if (held == HoldEvent.Long) st.Rowing = st.Start.Tile || st.Start.Plate >= 0;
            string stopped = null;
            if (st.Rowing) stopped = LayRow(s);
            st.Note = answer.Note ?? slot.Note;
            st.Why = stopped ?? reason ?? st.Note;
            bool takes = HandRules.TakesPlace(slot.Kind == SlotKind.Door, slot.Taken, slot.Replaces, slot.Wall, slot.WallKey);
            st.Band = Colour(HandRules.LookOf(reason, takes || st.Note != null));
            st.Hints = st.Rowing ? RowHints
                : steps && slot.Plate < 0 ? s.Colourable ? WallFloorHints : PlainWallFloorHints
                : steps ? s.Colourable ? StepHints : PlainStepHints
                : HandRules.LaysRows(st.Key) ? s.Colourable ? FloorHints : PlainFloorHints
                : turns ? s.Colourable ? TurnHints : PlainTurnHints
                : lifts ? s.Colourable ? LiftHints : PlainLiftHints
                : s.Colourable ? PartHints : PlainPartHints;
            Pose(st, slot, Place(slot, answer) + up, out var goes, out var turned);
            BuildMode.Ease(s, goes, turned);
            st.Over = reason == null && (slot.Taken != null || slot.Replaces != null) ? slot : null;
            // Refused: the lone tile, and its neighbours as they were.
            if (st.Key == Shapes.RoofTile) st.Tile(s.Player, s.Held, reason == null ? slot : null, st.Rowing ? st.Row : null);
            // A door: the doorway it makes of the wall, which is hidden with what else goes.
            if (st.Piece) st.Door(s.Player, s.Held, reason == null && slot.Kind == SlotKind.Door ? slot : null);

            if (held == HoldEvent.Tap || held == HoldEvent.LongRelease)
            {
                var row = st.Rowing && st.Row.Count > 1 ? new List<Slot>(st.Row) : null;
                var start = st.Start;
                StopPress(s);
                PutIn(s, start, row);
            }
            else if (held == HoldEvent.Lost || st.Start != null && !s.Press.On) StopPress(s);
            else if (st.Start == null && !colouring && camera.Pressed(ModFlyButton.Use))
            {
                // A double press would put the next one, which came by itself, into the one just put down.
                if (s.CameByItself && Presses.TooSoon(s.LetGo, Time.unscaledTime)) return;
                if (reason != null)
                {
                    BuildMode.Say(s.Player, HandRules.Banner(st.Why, reason));
                    return;
                }
                if (st.Lifted != 0f)
                {
                    // PutIn takes a part into its place only: this one is put where it shows, and names the floor it goes with.
                    PutFree(s, goes, turned, Overlay.FloorAt(slot), slot.Kind == SlotKind.Line ? st.OwnSize : null);
                    return;
                }
                bool atPress = HandRules.PutsAtPress(st.Key, true);
                s.Press.Start(atPress ? HoldA.WindowLimit : HoldA.Limit);   // a floor's hold lays a row
                if (atPress) PutIn(s, slot, null);
                else
                {
                    st.Start = slot;
                    st.Towards = At(slot.Pos);
                }
            }
        }

        // The row from the pressed tile to where the view meets the floor's height; what ended it, or null.
        private static string LayRow(BuildMode.Session s)
        {
            var st = s.Slots;
            var aim = s.Camera.Aim;
            var start = st.Start;
            // A roof is mostly looked up at; a floor only down.
            if (aim.direction.y < -0.01f || start.Tile && aim.direction.y > 0.01f)
            {
                float along = (Place(start, Ground(st, start)).y - aim.origin.y) / aim.direction.y;
                if (along > 0f) st.Towards = aim.origin + aim.direction * Mathf.Min(along, RowReach);
            }
            var row = st.Map.Row(start, Floats(st.Towards), HandRules.RowMost);
            st.Row.Clear();
            st.LinesOld = true;
            int lift = Ground(st, start).Steps;
            foreach (var tile in row)
            {
                string no = Reason(tile, Ask(s, tile, lift));
                if (no != null) return no;
                st.Row.Add(tile);
            }
            return st.Row.Count == 0 || st.Row.Count >= HandRules.RowMost ? null : Next(st, start);
        }

        // Why the place after the row's last tile can't be had, when the view goes on past it.
        private static string Next(State st, Slot start)
        {
            var last = At(st.Row[st.Row.Count - 1].Pos);
            var turn = Turned(start.Rot);
            Vector3 side = turn * Vector3.right, ahead = turn * Vector3.forward, to = st.Towards - At(start.Pos);
            float a = Vector3.Dot(to, side), b = Vector3.Dot(to, ahead);
            bool across = Mathf.Abs(a) >= Mathf.Abs(b);
            float far = across ? a : b, cell = start.Size[across ? 0 : 2];
            var way = (across ? side : ahead) * Mathf.Sign(far);
            if (Mathf.Abs(far) - Vector3.Dot(last - At(start.Pos), way) < cell / 2f) return null;
            var next = last + way * cell;
            foreach (var slot in st.Map.For(st.Key, st.OwnSize))
                if (slot.Why != null && (At(slot.Pos) - next).sqrMagnitude < 0.25f) return slot.Why;
            return null;
        }

        // row: null for one part. The held part may be another one, or gone, afterwards.
        private static void PutIn(BuildMode.Session s, Slot slot, List<Slot> row)
        {
            var held = s.Held;
            var next = BuildMode.NextOf(s, held);
            // The next one comes in its own size, not in the gap's that this one closes.
            if (next != null && slot.Kind == SlotKind.Line && s.Slots.OwnSize != null) next.Size = s.Slots.OwnSize;
            float lift = slot.Kind == SlotKind.Foundation ? Ground(s.Slots, slot).Lift : 0f;
            s.Slots.Round = WayRound(s, slot);
            Pose(s.Slots, slot, Place(slot, Ground(s.Slots, slot)), out _, out var turned);
            var leaving = Again.Leaving(s, held, turned, true, slot.Kind == SlotKind.Line ? s.Slots.OwnSize : null);
            string no = row == null ? Overlay.PutIn(held, slot, lift, s.Slots.Piece ? s.Slots.Flip : s.Slots.Round, BuildMode.Idle, s.Player)
                : Overlay.PutRow(held, row, lift, BuildMode.Idle, s.Player);
            if (no != null) BuildMode.Say(s.Player, no);
            else
            {
                Again.Keep(s.Player, leaving);
                BuildMode.HasPut(s, next, held);
            }
        }

        // No slot in reach: a floor and a wall stand on the ground, a roof hangs at the aim.
        private static void Loose(BuildMode.Session s, LooseWay way, bool rightBlocked, bool leftBlocked, bool colouring)
        {
            var st = s.Slots;
            var camera = s.Camera;
            if (!leftBlocked) BuildMode.Turning(s, ModFlyButton.TurnLeft, -1f);
            if (!rightBlocked) BuildMode.Turning(s, ModFlyButton.TurnRight, 1f);
            bool up = camera.Pressed(ModFlyButton.Raise), down = camera.Pressed(ModFlyButton.Lower);
            if (up || down) s.Raise = HandRules.Stopped(s.Raise, st.Stop);   // from what showed
            if (up) BuildMode.Raise(s, 1);
            if (down) BuildMode.Raise(s, -1);
            var rotation = Quaternion.AngleAxis(s.Turn, Vector3.up) * s.Picked;
            Vector3 position;
            string reason;
            if (way == LooseWay.Upright)
            {
                if (!colouring && st.OwnSize != null) s.Held = Overlay.Resize(s.Held, st.OwnSize);
                position = Aim.Place(camera.Aim, s.Held.LocalBox, rotation, 0f, !s.Free, ModWorldObjects.Surface, out s.Snap);
                rotation = Aim.Yaw(s.Snap) * rotation;
                st.Stop = float.MinValue;
                // On a floor of ours it stays on the floor; else what's pointed at says how high.
                if (st.Map.FloorTop(position.x, position.z, position.y) is float top)
                {
                    position.y = top;
                    reason = null;
                }
                else
                {
                    var size = st.OwnSize ?? Overlay.ShapeSize(s.Held);
                    reason = Overlay.StandWall(camera.Aim, position, rotation, size, st.Key == "wall.door", out float y, out st.Note);
                    position.y = y;
                }
                position.y += s.Raise;
                reason = reason ?? Spot(s.Held, position, rotation) ?? Overlay.SeaProblem(s.Held, position, rotation);
                st.Hints = null;   // those of anything carried
            }
            else if (way == LooseWay.Hangs)
            {
                if (!colouring && st.OwnSize != null) s.Held = Overlay.Resize(s.Held, st.OwnSize);
                position = Aim.Place(camera.Aim, s.Held.LocalBox, rotation, s.Raise, !s.Free, ModWorldObjects.Surface, out s.Snap);
                rotation = Aim.Yaw(s.Snap) * rotation;
                st.Stop = float.MinValue;
                reason = st.Key == Shapes.RoofTile ? HandRules.TileLine : HandRules.RoofLine;
                if (st.Key == Shapes.RoofTile) st.Tile(s.Player, s.Held, null);
                st.Hints = s.Colourable ? BuildMode.HangingHints : BuildMode.PlainHangingHints;
            }
            else
            {
                if (!(BuildMode.StandHouse(s, s.Held, rotation) is Vector3 stand))
                {
                    if (camera.Pressed(ModFlyButton.Use)) BuildMode.Say(s.Player, BuildMode.NowhereLine);
                    return;
                }
                position = stand + Vector3.up * s.Raise;
                var size = st.OwnSize != null ? (float[])st.OwnSize.Clone() : Overlay.ShapeSize(s.Held);
                reason = Overlay.GroundLoose(ref position, rotation, size, s.Raise, Aim.FloorLift, out float depth, out var bump);
                st.Stop = s.Raise < 0f && position.y > stand.y + s.Raise ? position.y - stand.y : float.MinValue;
                if (down) s.Raise = HandRules.Stopped(s.Raise, st.Stop);
                if (reason == null && bump.Over > 0f) st.Note = Overlay.PokesThrough;
                size[1] = depth;
                if (!colouring) s.Held = Overlay.Resize(s.Held, size);
                reason = reason ?? Spot(s.Held, position, rotation) ?? Overlay.SeaProblem(s.Held, position, rotation);
            }
            st.Why = reason ?? st.Note;
            st.Band = Colour(HandRules.LookOf(reason, st.Note != null));
            BuildMode.Ease(s, position, rotation);
            if (colouring || !camera.Pressed(ModFlyButton.Use)) return;
            if (s.CameByItself && Presses.TooSoon(s.LetGo, Time.unscaledTime)) return;
            if (reason != null) BuildMode.Say(s.Player, HandRules.Banner(st.Why, reason));
            else PutFree(s, position, rotation);
        }

        // Not Overlay.Move: that keeps the depth the record had, and a floor's depth goes with its ground.
        // floor: the one it goes with, null for none. own: the next one's size, where this one took a place's.
        internal static void PutFree(BuildMode.Session s, Vector3 position, Quaternion rotation, string floor = null, float[] own = null)
        {
            var held = s.Held;
            var next = BuildMode.NextOf(s, held);
            if (next != null && own != null) next.Size = own;
            var one = new[] { new Placing { Live = held, Pos = position, Rot = rotation, Size = Overlay.ShapeSize(held), With = floor, ClearWith = true } };
            s.Press.Start(HoldA.WindowLimit);
            var leaving = Again.Leaving(s, held, rotation, true, own);
            string no = Overlay.PlaceAll(one, Overlay.NameOf(held) + " put down", BuildMode.Idle, s.Player);
            if (no != null) BuildMode.Say(s.Player, no);
            else
            {
                Again.Keep(s.Player, leaving);
                BuildMode.HasPut(s, next, held);
            }
        }

        internal static Color Colour(SlotLook look) => look == SlotLook.Refused ? Refused : look == SlotLook.TakesPlace ? TakesPlace : Free;

        // The guide lines: the row's other tiles; else the old place of a picked up part and a few others, the wheel's next
        // ones round the chosen place, or with none chosen the nearest. The chosen place has none: the part shows it.
        private static void ShowLines(BuildMode.Session s, Vector3 middle, Slot chosen)
        {
            var st = s.Slots;
            bool same = chosen == null ? st.LinesFor == null : Slot.Same(chosen, st.LinesFor);
            if (st.LinesOld || !same || (middle - st.LinesAt).sqrMagnitude > LinesMoved * LinesMoved) FindLines(s, middle, chosen, same);
            st.LinesOld = false;
            SlotLines.Draw(s.Player, st.Lines);
            SlotLines.DrawHints(s.Player, st.Strokes);
        }

        private static void FindLines(BuildMode.Session s, Vector3 middle, Slot chosen, bool same)
        {
            var st = s.Slots;
            var shown = new List<Slot>(st.Listed);
            st.Lines.Clear();
            st.Strokes.Clear();
            st.Listed.Clear();
            st.LinesAt = middle;
            st.LinesFor = chosen;
            if (st.Rowing)
            {
                for (int i = 1; i < st.Row.Count; i++) st.Lines.Add(st.Row[i]);
                return;
            }
            var slots = st.Map.For(st.Key, st.OwnSize);
            Slot old = null;
            float nearest = 0.25f;
            if (st.Old is Vector3 was)
                foreach (var slot in slots)
                {
                    Pose(st, slot, At(slot.Pos), out var there, out _);
                    if ((there - was).sqrMagnitude >= nearest) continue;
                    old = slot;
                    nearest = (there - was).sqrMagnitude;
                }
            if (old != null) st.Lines.Add(old);

            var candidates = new List<Slot>();
            var aim = s.Camera.Aim;
            float[] from = Floats(aim.origin), way = Floats(aim.direction.normalized);
            bool round = false;
            Func<Slot, double> cost;
            if (chosen != null)
            {
                var seen = st.Seen;
                round = st.Pick.Others(slots, from, way, LinesAsked, seen, candidates);
                cost = slot => SlotPick.RoundCost(slot, from, way[0], way[1], way[2], seen);
            }
            else
            {
                cost = slot => (At(slot.Pos) - middle).magnitude;
                var free = new List<Slot>();
                foreach (var slot in slots)
                    if (IsFree(slot) && cost(slot) <= HandRules.LineFar) free.Add(slot);
                HandRules.Nearest(free, slot => (float)cost(slot), free.Count, candidates);
            }

            var wanted = new List<Slot>();
            foreach (var slot in candidates)
            {
                if (wanted.Count >= HandRules.LinesMost) break;
                if (Offered(s, slot, middle, chosen, old, wanted)) wanted.Add(slot);
            }
            // By cost, the listed ones stay until another is clearly cheaper; round a joint the order says it all.
            if (same && !round && shown.Count > 0)
            {
                var before = new List<Slot>();
                var all = new List<Slot>(wanted);
                foreach (var listed in shown)
                    foreach (var slot in slots)
                    {
                        if (!Slot.Same(slot, listed)) continue;
                        if (all.Contains(slot)) before.Add(slot);
                        else if (IsFree(slot) && (chosen != null ? cost(slot) < double.MaxValue : cost(slot) <= HandRules.LineFar)
                            && Offered(s, slot, middle, chosen, old, wanted))
                        {
                            before.Add(slot);
                            all.Add(slot);
                        }
                        break;
                    }
                wanted = HandRules.Keep(before, all, cost, HandRules.LinesMost, SlotPick.Better);
            }
            bool post = st.Piece && Overlay.PieceStands(st.Key);
            foreach (var slot in wanted)
            {
                st.Listed.Add(slot);
                if (slot.Kind != SlotKind.Edge && slot.Kind != SlotKind.Line && slot.Kind != SlotKind.Door)
                {
                    st.Lines.Add(slot);
                    continue;
                }
                Overlay.GroundLine(slot, Ground(st, slot).Lift, out var a, out var b);
                if (post) a = b = (a + b) / 2f;
                st.Strokes.Add(new SlotLines.Hint
                {
                    A = a, B = b, Post = slot.Kind == SlotKind.Line,
                    Wide = slot.Kind == SlotKind.Door ? slot.WallSize[2] + DoorStroke : Slot.StrokeWide,
                });
            }
        }

        // A wall that a door goes into is as free for it as a bare edge.
        private static bool IsFree(Slot slot) => (slot.Taken == null || slot.Taken == slot.Wall) && slot.Why == null;

        // Free, near, not where another one with lines or the chosen one is, and not a mission place.
        private static bool Offered(BuildMode.Session s, Slot slot, Vector3 middle, Slot chosen, Slot old, List<Slot> listed)
        {
            if (slot == old || !IsFree(slot) || (At(slot.Pos) - middle).sqrMagnitude > HandRules.MapRadius * HandRules.MapRadius) return false;
            if (chosen != null && Doubled(slot, chosen) || old != null && Doubled(slot, old)) return false;
            foreach (var other in listed)
                if (Doubled(slot, other)) return false;
            return Ask(s, slot).Spot == null;
        }

        private static bool Doubled(Slot a, Slot b) => (At(a.Pos) - At(b.Pos)).sqrMagnitude < 0.25f;
    }
}
