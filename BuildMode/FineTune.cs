// Fine tuning in Build Mode: the small window after hold A, the buttons, the camera round the thing and the hint bar.
// MapOverlay holds the thing and keeps it (Tuning.cs); this only says what each press means.
using System;
using System.Collections.Generic;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;

namespace BuildModeMod
{
    internal static class FineTune
    {
        internal const string PositionLabel = "Fine tune position", RotationLabel = "Fine tune rotation", DoneLabel = "Done";
        internal const string SameHeightLine = "It stays at this height.";
        internal const string PhysicsLine = "Physics is off now, so it stays like this.";

        /// <summary>One player's fine tuning.</summary>
        internal sealed class State
        {
            internal ModWindow Window;   // the small one after hold A
            internal ModWorldObject Choosing;   // the thing that window is about
            internal ModWorldObject Want;   // asked for from a window: it starts once the buttons are up
            internal bool WantTurn;
            internal Tune Tune;
            internal bool Turning, Armed;
            internal float Low, High;   // how long Q and E, or LT and RT, have been down: TuneRules.Key
            internal int Used;   // the arrow or ring last moved along or about: TuneRules.Strongest
            internal readonly List<Slot> WasHere = new List<Slot>();

            internal bool Busy => Window != null || Want != null || Tune != null;
        }

        private static readonly ModHint[] Slide = Position(true), SlideLevel = Position(false);
        private static readonly ModHint[] LeanHints =
        {
            new ModHint(ModFlyButton.Use, "Keep"), ModHint.Move("Lean"), new ModHint(ModFlyButton.FlyDown, ""),
            new ModHint(ModFlyButton.FlyUp, ""), new ModHint(ModFlyButton.TurnLeft, ""),
            new ModHint(ModFlyButton.TurnRight, "Turn"), ModHint.Arrows("One degree"), new ModHint(ModFlyButton.Extra2, "Straighten"),
            new ModHint(ModFlyButton.Extra1, "Position"), new ModHint(ModFlyButton.Back, "Put it back"), BuildMode.D,
        };
        private static readonly ModHint[] TurnHints =
        {
            new ModHint(ModFlyButton.Use, "Keep"), new ModHint(ModFlyButton.FlyDown, ""), new ModHint(ModFlyButton.FlyUp, ""),
            new ModHint(ModFlyButton.TurnLeft, ""), new ModHint(ModFlyButton.TurnRight, "Turn"),
            new ModHint(ModFlyButton.Extra1, "Position"), new ModHint(ModFlyButton.Back, "Put it back"), BuildMode.D,
        };
        private static readonly ModHint[] ChooseNext =
        {
            new ModHint(ModFlyButton.Use, "Choose"), new ModHint(ModFlyButton.Back, "Done, take the next one"),
        };
        private static readonly ModHint[] Choose =
        {
            new ModHint(ModFlyButton.Use, "Choose"), new ModHint(ModFlyButton.Back, DoneLabel),
        };

        private static ModHint[] Position(bool height)
        {
            var hints = new List<ModHint> { new ModHint(ModFlyButton.Use, "Keep"), ModHint.Move("Move") };
            if (height)
            {
                hints.Add(new ModHint(ModFlyButton.FlyDown, ""));
                hints.Add(new ModHint(ModFlyButton.FlyUp, "Down, up"));
            }
            hints.Add(new ModHint(ModFlyButton.TurnLeft, ""));
            hints.Add(new ModHint(ModFlyButton.TurnRight, "Turn"));
            hints.Add(ModHint.Arrows("Tiny step"));
            hints.Add(new ModHint(ModFlyButton.Extra1, "Rotation"));
            hints.Add(new ModHint(ModFlyButton.Back, "Put it back"));
            hints.Add(BuildMode.D);
            return hints.ToArray();
        }

        /// <summary>A was held after putting something down: the small window, when it can be fine tuned at all.</summary>
        internal static bool AfterHold(ModPlayer player, ModWorldObject o)
        {
            var s = BuildMode.SessionOf(player);
            if (s == null || s.Fine.Busy || o == null || !o.IsValid) return false;
            var state = s.Fine;
            state.Choosing = o;
            var window = ModUI.OpenWindow(Plugin.Instance, player, Overlay.NameOf(o), page => Build(page, state), w =>
            {
                if (state.Window != w) return;
                state.Window = null;
                state.Choosing = null;
                BuildMode.Settle(player);
            }, new ModWindowOptions { Placement = ModWindowPlacement.DockedRight, Size = ModWindowSize.Small });
            if (!window.Active)
            {
                Plugin.L.LogWarning("The fine tuning window didn't open: " + window.Error);
                state.Choosing = null;
                return false;
            }
            state.Window = window;
            return true;
        }

        private static void Build(MenuPage page, State state)
        {
            var o = state.Choosing;
            if (o == null || !o.IsValid) return;
            Rows(page, o, turn =>
            {
                state.Want = o;
                state.WantTurn = turn;
                state.Window?.Close();
            });
            page.AddButton(DoneLabel, BuildMenu.TabIcon("tune_done"), () => state.Window?.Close());
        }

        /// <summary>The two rows of every window, greyed with the reason when the thing can't be fine tuned.</summary>
        internal static void Rows(MenuPage page, ModWorldObject o, Action<bool> choose)
        {
            string why = WhyGreyed(o);
            var position = page.AddButton(PositionLabel, BuildMenu.TabIcon("tune_move"), () => choose(false));
            var rotation = page.AddButton(RotationLabel, BuildMenu.TabIcon("tune_turn"), () => choose(true));
            if (why == null) return;
            position.Enabled = rotation.Enabled = false;
            position.Help = rotation.Help = why;
            page.AddNote(why);
        }

        private static string WhyGreyed(ModWorldObject o)
        {
            if ((o.IsVehicle || o.IsStanding) && o.IsInUse) return BuildMode.InUseLine;
            if (o.IsScenery && !o.IsReady) return BuildMode.NotYetTuneLine;
            return Overlay.TuneAllows(o).Why;
        }

        /// <summary>From the X window: straight in, once that press is over.</summary>
        internal static void Ask(ModPlayer player, ModWorldObject o, bool turn)
        {
            var s = BuildMode.SessionOf(player);
            if (s == null || s.Fine.Busy) return;
            s.Fine.Want = o;
            s.Fine.WantTurn = turn;
        }

        /// <summary>One frame; false when this player isn't fine tuning.</summary>
        internal static bool Step(BuildMode.Session s)
        {
            var state = s.Fine;
            if (!state.Busy) return false;
            var camera = s.Camera;
            if (camera.AtRange) BuildMode.Say(s.Player, BuildMode.LeashLine);
            if (state.Window != null)
            {
                var o = state.Choosing;
                if (!o.IsValid) { state.Window.Close(); return true; }
                ModWorldObjects.Highlight(s.Player, o);
                ModHints.Set(Plugin.Instance, s.Player, "", s.Next != null ? ChooseNext : Choose, false);
                return true;
            }
            if (state.Tune == null) Begin(s);
            else Run(s);
            return true;
        }

        private static void Begin(BuildMode.Session s)
        {
            var state = s.Fine;
            var o = state.Want;
            if (!BuildMode.ButtonsUp(s.Camera)) return;
            state.Want = null;
            if (!o.IsValid) { BuildMode.Say(s.Player, BuildMode.GoneLine); return; }
            bool loose = !o.IsFixed && !o.IsPlain && !o.IsStanding && !o.IsVehicle && !o.IsScenery;
            var tune = Overlay.BeginTune(o, s.Player, out string why);
            if (tune == null) { BuildMode.Say(s.Player, why); return; }
            state.Tune = tune;
            state.Turning = state.WantTurn;
            state.Armed = true;
            state.Used = 0;
            state.Low = state.High = -1f;
            state.WasHere.Clear();
            state.WasHere.Add(Footprint(tune.Start, tune.StartRotation, Overlay.BoxFor(o)));
            if (loose) BuildMode.Say(s.Player, PhysicsLine);
            s.Camera.Orbit(() => tune.Position + tune.Rotation * Overlay.BoxFor(o).center);
            Snapping.Changed();   // a part has left its slot
        }

        /// <summary>The outline on the ground of a box that stands there: what SlotLines draws flat.</summary>
        internal static Slot Footprint(Vector3 position, Quaternion rotation, Bounds box)
        {
            var under = position + rotation * (box.center - new Vector3(0f, box.extents.y, 0f));
            var ahead = rotation * Vector3.forward;
            var level = Quaternion.AngleAxis(Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg, Vector3.up);
            return new Slot
            {
                Kind = SlotKind.Foundation, Size = new[] { 2f * box.extents.x, 0f, 2f * box.extents.z },
                Pos = new[] { under.x, under.y, under.z }, Rot = new[] { level.x, level.y, level.z, level.w },
            };
        }

        private static void Run(BuildMode.Session s)
        {
            var state = s.Fine;
            var tune = state.Tune;
            var camera = s.Camera;
            var o = tune.Object;
            if (!o.IsValid)
            {
                End(s);
                BuildMode.Say(s.Player, BuildMode.GoneLine);
                return;
            }
            if (camera.Pressed(ModFlyButton.Use))
            {
                string no = tune.Keep(BuildMode.Idle);
                if (no == null) { End(s); return; }
                BuildMode.Say(s.Player, no);
            }
            else if (camera.Pressed(ModFlyButton.Back))
            {
                tune.Cancel();
                End(s);
                return;
            }
            else if (camera.Pressed(ModFlyButton.Delete))
            {
                tune.Cancel();   // back to where it was: undo brings it there
                End(s);
                BuildMode.DeleteSoon(s, o, false);
                return;
            }
            if (camera.Pressed(ModFlyButton.Extra1))
            {
                state.Turning = !state.Turning;
                state.Used = 0;
                state.Low = state.High = -1f;
            }
            Move(s);
            Arrows(s);
            SlotLines.Draw(s.Player, state.WasHere);
            ModWorldObjects.Highlight(s.Player, o);
            bool free = tune.Allows.Rotation == TuneTurn.Free;
            var hints = state.Turning ? free ? LeanHints : TurnHints : tune.Allows.Position == TuneShift.Free ? Slide : SlideLevel;
            ModHints.Set(Plugin.Instance, s.Player, TuneRules.Title(state.Turning, Amount(tune, state.Turning, camera.Aim.direction)), hints, false);
        }

        private static void Move(BuildMode.Session s)
        {
            var state = s.Fine;
            var tune = state.Tune;
            var camera = s.Camera;
            var view = camera.Aim.direction;
            float seconds = Time.deltaTime;
            Vector3 position = tune.Position, stick = camera.MoveInput;
            Quaternion rotation = tune.Rotation;
            var arrow = camera.Arrow;
            bool moved = false;
            if (!state.Turning)
            {
                if (stick.x != 0f || stick.z != 0f) { position = Tuning.Slide(position, view, stick.x, stick.z, seconds); moved = true; }
                if (arrow.x != 0 || arrow.y != 0) { position = Tuning.Nudge(position, rotation, view, arrow); moved = true; }
                bool stays = tune.Allows.Position != TuneShift.Free;
                if (stays && (state.Low == 0f && Down(camera, ModFlyButton.FlyDown) || state.High == 0f && Down(camera, ModFlyButton.FlyUp)))
                    BuildMode.Say(s.Player, SameHeightLine);
                float up = UpDown(state, camera, Tuning.Step, Tuning.LiftSpeed);
                if (up != 0f && !stays) { position.y += up; moved = true; }
                if (moved)
                {
                    Sides(rotation, view, out var right, out var ahead);
                    var by = position - tune.Position;
                    state.Used = TuneRules.Strongest(Vector3.Dot(by, right), by.y, Vector3.Dot(by, ahead));
                }
            }
            else if (tune.Allows.Rotation == TuneTurn.Free)
            {
                if (stick.x != 0f || stick.z != 0f)
                {
                    rotation = Tuning.Lean(rotation, view, stick.x, stick.z, seconds);
                    state.Used = TuneRules.Ring(stick.x, stick.z);
                    moved = true;
                }
                if (arrow.x != 0 || arrow.y != 0)
                {
                    rotation = Tuning.NudgeLean(rotation, view, arrow);
                    state.Used = TuneRules.Ring(arrow.x, arrow.y);
                    moved = true;
                }
                if (camera.Pressed(ModFlyButton.Extra2))
                {
                    rotation = Tuning.Straighten(rotation, Overlay.UprightOf(tune.Object));
                    state.Used = 0;
                    moved = true;
                }
            }
            float notch = TuneRules.Notch(camera.WheelFine);
            float turn = Held(camera, ModFlyButton.TurnRight, Tuning.StepTurn, Tuning.TurnSpeed, notch)
                - Held(camera, ModFlyButton.TurnLeft, Tuning.StepTurn, Tuning.TurnSpeed, notch);
            // In Rotation Q turns left and E right, as the wheel down and up.
            if (state.Turning) turn += UpDown(state, camera, Tuning.StepTurn, Tuning.TurnSpeed);
            if (turn != 0f)
            {
                rotation = Tuning.TurnBy(rotation, turn);
                if (state.Turning) state.Used = TuneRules.AboutUp;
                moved = true;
            }
            if (moved && !tune.Set(position, rotation))
                BuildMode.Say(s.Player, tune.Object.IsSpawned ? BuildMode.NowhereLine : BuildMode.HomeLine);
        }

        // The two level lines the arrows and rings go by: the thing's sides nearest to the view's right and ahead.
        private static void Sides(Quaternion rotation, Vector3 view, out Vector3 right, out Vector3 ahead) =>
            Tuning.Sides(rotation, view, out right, out ahead);

        // In Position an arrow each way, the one last moved along yellow; in Rotation a ring about each line.
        private static void Arrows(BuildMode.Session s)
        {
            var state = s.Fine;
            var tune = state.Tune;
            var box = Overlay.BoxFor(tune.Object);
            var centre = tune.Position + tune.Rotation * box.center;
            Sides(tune.Rotation, s.Camera.Aim.direction, out var right, out var ahead);
            float size = Mathf.Max(box.extents.x, Mathf.Max(box.extents.y, box.extents.z));
            var player = s.Player;
            if (state.Turning)
            {
                float radius = TuneRules.Reach(size);
                Gizmo.Ring(player, centre, Vector3.up, radius, state.Used == TuneRules.AboutUp ? Gizmo.InUse : Gizmo.Green);
                if (tune.Allows.Rotation != TuneTurn.Free) return;
                Gizmo.Ring(player, centre, right, radius, state.Used == TuneRules.AboutSide ? Gizmo.InUse : Gizmo.Red);
                Gizmo.Ring(player, centre, ahead, radius, state.Used == TuneRules.AboutAhead ? Gizmo.InUse : Gizmo.Blue);
                return;
            }
            void Arrow(Vector3 way, float half, int used, Color32 colour) =>
                Gizmo.Arrow(player, centre, way, TuneRules.Reach(half), state.Used == used ? Gizmo.InUse : colour);
            float wide = Aim.Half(box, tune.Rotation, right), deep = Aim.Half(box, tune.Rotation, ahead);
            Arrow(right, wide, 1, Gizmo.Red);
            Arrow(-right, wide, -1, Gizmo.Red);
            Arrow(ahead, deep, 3, Gizmo.Blue);
            Arrow(-ahead, deep, -3, Gizmo.Blue);
            if (tune.Allows.Position != TuneShift.Free) return;
            float tall = Aim.Half(box, tune.Rotation, Vector3.up);
            Arrow(Vector3.up, tall, 2, Gizmo.Green);
            // Down only while it's the way in use: it would mostly be in the ground.
            if (state.Used == -2) Arrow(Vector3.down, tall, -2, Gizmo.Green);
        }

        // On a keyboard Q and E are movement, not buttons of the fly camera: only a pad's triggers press FlyDown and FlyUp.
        private static bool Down(ModFlyCamera camera, ModFlyButton button)
        {
            float way = button == ModFlyButton.FlyUp ? 1f : -1f;
            return camera.MoveInput.y * way > 0.5f || camera.Pressed(button) || camera.HeldFor(button) > 0f;
        }

        private static float UpDown(State state, ModFlyCamera camera, float step, float aSecond) =>
            TuneRules.Key(Down(camera, ModFlyButton.FlyUp), ref state.High, step, aSecond, Time.deltaTime, Time.unscaledDeltaTime)
            - TuneRules.Key(Down(camera, ModFlyButton.FlyDown), ref state.Low, step, aSecond, Time.deltaTime, Time.unscaledDeltaTime);

        private static float Held(ModFlyCamera camera, ModFlyButton button, float step, float aSecond, float notch) =>
            TuneRules.Amount(camera.Tapped(button), camera.HeldFor(button), camera.Wheeled(button), step, aSecond, notch, Time.deltaTime);

        // How far it has come, or leans and has turned, seen from where the player looks.
        private static string Amount(Tune tune, bool turning, Vector3 view)
        {
            if (!turning) return TuneRules.Distance((tune.Position - tune.Start).magnitude);
            var by = tune.Rotation * Quaternion.Inverse(tune.StartRotation);
            Tuning.Axes(view, out var ahead, out var right);
            var up = by * Vector3.up;
            var forward = by * ahead;
            return TuneRules.Angle(Degrees(Vector3.Dot(up, right)), Degrees(Vector3.Dot(up, ahead)),
                Mathf.Atan2(Vector3.Dot(forward, right), Vector3.Dot(forward, ahead)) * Mathf.Rad2Deg);
        }

        private static float Degrees(float sine) => Mathf.Asin(Mathf.Clamp(sine, -1f, 1f)) * Mathf.Rad2Deg;

        // The tune is over, kept or put back: the camera flies again.
        private static void End(BuildMode.Session s)
        {
            s.Fine.Tune = null;
            s.Fine.WasHere.Clear();
            s.Camera.StopOrbit();
            BuildMode.Settle(s.Player);
            Snapping.Changed();
        }

        /// <summary>Whatever is being tuned goes back, and the window and what was waiting go.</summary>
        internal static void Drop(BuildMode.Session s)
        {
            var state = s.Fine;
            state.Want = null;
            var window = state.Window;
            state.Window = null;
            state.Choosing = null;
            window?.Close();
            if (state.Tune == null) return;
            state.Tune.Cancel();
            End(s);
        }
    }
}
