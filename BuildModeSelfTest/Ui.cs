using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static ModPlayer Player(int i) => Net.LocalPlayers.FirstOrDefault(p => p.LocalIndex == i);

        private static string Rows(ModPlayer p) =>
            string.Join(" | ", KitProbe.Rows(p).Select(r => $"{r.Kind} '{r.Label}'{(string.IsNullOrEmpty(r.Value) ? "" : " = " + r.Value)}").ToArray());

        private static IEnumerator OpenFurniture(ModPlayer p)
        {
            ModMenu.Open(p);
            yield return Wait(0.8f);
            Check("the furniture page opens", KitProbe.OpenEntry(p, "Furniture"), Rows(p));
            yield return Wait(0.5f);
        }

        private static string Infos(ModPlayer p) =>
            string.Join(" / ", KitProbe.Rows(p).Where(r => r.Kind == "info" || r.Kind == "note").Select(r => r.Label).ToArray());

        private static string Fits(IEnumerable<KitProbeRow> rows) =>
            string.Join(", ", rows.Select(r => $"'{r.Label}' {r.LabelFits} {r.LabelWidth:F0}/{r.LabelRoom:F0}").ToArray());

        private static bool Fit(IEnumerable<KitProbeRow> rows) =>
            rows.Where(r => r.Kind != "info" && r.Kind != "note" && r.Kind != "back").All(r => r.LabelFits);

        /// <summary>The screens. Each part starts from a known state and runs whatever the one before it did.</summary>
        private IEnumerator UiChecks()
        {
            yield return Guard("the Tab menu page and list", PageAndList(), 120f);
            yield return Guard("the window", WindowPart(), 120f);
            yield return Guard("split-screen", SplitPart(), 300f);
            yield return DropJoinedPlayers();
            yield return Guard("delete and put back", DeletePart(), 180f);
        }

        /// <summary>Home, no window or menu open, both couches and the lamp fixed as far as they're there.</summary>
        private IEnumerator Ready(Outcome result)
        {
            result.Ok = false;
            var p = Player(0);
            if (p != null)
            {
                KitProbe.Window(p)?.Close();
                ModMenu.Close(p);
            }
            if (Couch() == null || LocalPc() == null || Vector3.Distance(LocalPc().GetPlayerTransform().position, CouchAt) > 8f) yield return GoHome(new Outcome());
            foreach (var o in new[] { Couch(), Couch2(), Lamp() })
                if (o != null && !o.IsFixed) Info($"fixing {Overlay.NameOf(o)} for this part: {Overlay.Fix(o)}");
            yield return Wait(0.6f);
            result.Ok = Player(0) != null && Couch() != null;
            if (!result.Ok) Check("player 1 and the couch are there", false, $"player {Player(0) != null}, couch {Couch() != null}, WhyNot {Overlay.WhyNot ?? "-"}, {Statuses()}");
        }

        private IEnumerator PageAndList()
        {
            var ready = new Outcome();
            yield return Ready(ready);
            if (!ready.Ok) yield break;
            var p = Player(0);
            int n = Overlay.Changes.Count;
            string sub = $"Your changes ({n})";
            yield return OpenFurniture(p);
            var rows = KitProbe.Rows(p);
            Check("the page has the list's entry and no 'Change furniture', and they fit",
                !rows.Any(r => r.Label == "Change furniture") && rows.Any(r => r.Label == sub) && Fit(rows),
                $"{Rows(p)}; hints {KitProbe.Hints(p)}; {Fits(rows)}");
            yield return Shot("page");
            KitProbe.Press(p, sub);
            yield return Wait(0.6f);
            var list = KitProbe.Rows(p).Where(r => r.Kind == "item").ToList();
            Check("the list has one line per change: the name, the distance, and what it is on the help line; every name fits",
                n > 0 && list.Count == n && Fit(list) && list.All(r => System.Text.RegularExpressions.Regex.IsMatch(r.Value, @"^\d+ m$") && r.Help == "Fixed in place"),
                $"{n} change(s), {list.Count} line(s); {Rows(p)}; help '{list.FirstOrDefault()?.Help}'; {Fits(list)}");
            yield return Shot("list");
            var lamp = Lamp();
            bool opened = KitProbe.Press(p, NameNow("Lamp 1"));
            yield return Wait(0.6f);
            rows = KitProbe.Rows(p);
            Check("the lamp's page says it's fixed and what letting loose does, with only 'Let loose' enabled",
                opened && KitProbe.Title(p) == NameNow("Lamp 1") && Infos(p).StartsWith("Fixed in place, ") && Infos(p).Contains(FurniturePage.LooseNote)
                    && rows.Count(r => r.Kind == "button" && r.Enabled) == 1 && rows.Any(r => r.Label == "Let loose" && r.Enabled) && Fit(rows),
                $"opened {opened}, title '{KitProbe.Title(p)}', '{Infos(p)}'; {Rows(p)}");
            yield return Shot("list-item");
            bool pressed = KitProbe.Press(p, "Let loose");
            yield return Wait(1f);
            Check("'Let loose' lets the lamp loose, removes its record, and the page says so",
                pressed && lamp != null && !lamp.IsFixed && Overlay.Changes.Count == n - 1 && Infos(p).Contains(FurniturePage.LetLoose) && !KitProbe.Rows(p).Any(r => r.Kind == "button"),
                $"pressed {pressed}, lamp fixed {lamp?.IsFixed}, {n} -> {Overlay.Changes.Count}, '{Infos(p)}'; {Rows(p)}");
            yield return Shot("let-loose");
            KitProbe.Back(p);
            yield return Wait(0.6f);
            Check("Back shows the list without the lamp", KitProbe.Rows(p).Count(r => r.Kind == "item") == n - 1 && !KitProbe.Labels(p).Contains(NameNow("Lamp 1")), Rows(p));
            ModMenu.Close(p);
            yield return Wait(0.5f);
        }

        private static void Face(int localIndex, Vector3 at, float? pitch = null)
        {
            var cam = ModCameras.All.FirstOrDefault(c => c.Player != null && c.Player.LocalIndex == localIndex);
            var game = cam != null ? cam.Camera.GetComponentInParent<GameplayCamera>() : null;
            var focus = game != null ? game.GetCameraFocus() as CameraFocusPlayerCharacter : null;
            if (focus == null) { Info($"no follow camera for player {localIndex + 1}"); return; }
            var pc = LocalPcs().OrderBy(x => x.GetLocalPlayerid()).ElementAt(localIndex);
            var heading = at - pc.GetPlayerTransform().position;
            heading.y = 0f;
            var axis = focus.GetRotationAxis();
            axis.y = Quaternion.LookRotation(heading).eulerAngles.y;
            if (pitch != null) axis.x = pitch.Value;
            focus.SetRotationAxis(axis);
        }

        // ------------------------------------------------------------------ where to stand

        /// <summary>Metres along the ground from the hips to the object's nearest collider, as ModWorldObjects.Near and ModInteract measure it.</summary>
        private static float GroundDistance(GameObject go, Vector3 hips, out Vector3 nearest)
        {
            float best = float.MaxValue;
            nearest = go.transform.position;
            foreach (var c in go.GetComponentsInChildren<Collider>())
            {
                if (!c.enabled) continue;
                var b = c.bounds;
                if (b.max.y < hips.y - 0.6f || b.min.y > hips.y + 1.2f) continue;
                var probe = new Vector3(hips.x, Mathf.Clamp(hips.y, b.min.y, b.max.y), hips.z);
                var q = c is MeshCollider m && !m.convex ? b.ClosestPoint(probe) : c.ClosestPoint(probe);
                float d = new Vector2(q.x - hips.x, q.z - hips.z).magnitude;
                if (d < best) { best = d; nearest = q; }
            }
            return best;
        }

        /// <summary>What stands between two points, on every layer (a closed door counts), other than players and the object itself.</summary>
        private static List<string> Between(Vector3 from, Vector3 to, Transform own) =>
            Physics.RaycastAll(from, (to - from).normalized, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore)
                .Where(h => !Ignored(h.collider) && !h.collider.transform.IsChildOf(own))
                .Select(h => $"{h.collider.name} ({LayerMask.LayerToName(h.collider.gameObject.layer)})").ToList();

        private const float HipsUp = 0.9f;   // roughly, for a place nobody stands on yet; the log has the real distance

        /// <summary>A free place this far from the couch's nearest side, with nothing between; first where the player already stood (its front).</summary>
        private Vector3? PointingStand(GameObject couch, Vector3? notNear = null)
        {
            var box = Box(couch);
            var front = Flat(_lastStand - box.center);
            foreach (float gap in new[] { 1.2f, 0.9f, 0.6f })
                foreach (float turn in new[] { 0f, 20f, -20f, 40f, -40f, 65f, -65f, 90f, -90f, 120f, -120f, 150f, -150f, 180f })
                {
                    var dir = Quaternion.Euler(0f, turn, 0f) * front;
                    for (float r = 0.3f; r < 6f; r += 0.1f)
                    {
                        var p = box.center + dir * r;
                        var hips = new Vector3(p.x, box.min.y + HipsUp, p.z);
                        if (GroundDistance(couch, hips, out _) < gap) continue;
                        // The first point this far out along this direction: it fits or the direction doesn't.
                        if (notNear != null && new Vector2(p.x - notNear.Value.x, p.z - notNear.Value.z).magnitude < 1f) break;
                        var floors = Physics.RaycastAll(new Vector3(p.x, box.max.y + 0.3f, p.z), Vector3.down, 20f, _mask, QueryTriggerInteraction.Ignore)
                            .Where(h => !Ignored(h.collider)).OrderBy(h => h.distance).ToList();
                        if (floors.Count == 0 || Mathf.Abs(floors[0].point.y - box.min.y) > 0.25f) break;
                        float floor = floors[0].point.y;
                        if (Physics.OverlapCapsule(new Vector3(p.x, floor + 0.47f, p.z), new Vector3(p.x, floor + 1.45f, p.z), 0.35f, _mask, QueryTriggerInteraction.Ignore).Any(c => !Ignored(c))) break;
                        if (Between(new Vector3(p.x, floor + HipsUp + 0.4f, p.z), box.center, couch.transform).Count > 0) break;
                        return new Vector3(p.x, floor, p.z);
                    }
                }
            return null;
        }

        private static string Named(ModWorldObject o) => o == null || !o.IsValid ? "nothing" : $"{Overlay.NameOf(o)} at {o.GameObject.transform.position:F1}";

        /// <summary>Player 1 stands by the couch and faces it.</summary>
        private IEnumerator StandBy(string when, Outcome result)
        {
            result.Ok = false;
            var ready = new Outcome();
            yield return Ready(ready);
            if (!ready.Ok) yield break;
            var couch = Couch();
            var stand = PointingStand(couch.GameObject);
            if (stand == null) { Check($"{when}: there is a free place to stand by the couch", false, $"box {Box(couch.GameObject).center:F2} size {Box(couch.GameObject).size:F2}"); yield break; }
            yield return PlaceUp(stand.Value, Box(couch.GameObject).center);
            result.Ok = true;
        }

        // ------------------------------------------------------------------ the parts

        private IEnumerator WindowPart()
        {
            var reached = new Outcome();
            yield return StandBy("before the window", reached);
            var p = Player(0);
            if (p == null || Couch() == null) yield break;
            FurnitureWindow.Open(p, Couch());
            yield return Wait(1f);
            var window = KitProbe.Window(p);
            if (window == null) { Check("the window opens by code", false); yield break; }
            var rows = KitProbe.Rows(p);
            var physics = rows.FirstOrDefault(r => r.Label == "Physics");
            Check("the window has Physics (Off), its note, Delete, and the frame's own Close",
                window.Title == NameNow("Couch 2") && physics != null && physics.Value == KitProbe.Off && physics.Enabled && rows.Any(r => r.Label == "Delete") && !rows.Any(r => r.Label == "Close")
                    && KitProbe.CloseLabel(p) == "Close" && Infos(p).Contains(FurnitureWindow.FixedNote) && Fit(rows),
                $"title '{window.Title}', {Rows(p)}; close '{KitProbe.CloseLabel(p)}', hints {KitProbe.Hints(p)}; {Fits(rows)}");
            yield return Shot("window");

            var couch = Couch();
            int before = Overlay.Changes.Count;
            KitProbe.Move(p, "Physics", 1);
            yield return Wait(0.7f);
            bool loose = couch.IsValid && !couch.IsFixed && !Body(couch).isKinematic;
            int after = Overlay.Changes.Count;
            Check("Physics On lets it loose, removes the record, and the note says it goes back", loose && after == before - 1 && Infos(p).Contains(FurnitureWindow.LooseNote),
                $"loose {loose}, {before} -> {after} change(s), '{Infos(p)}'");
            yield return Shot("window-loose");
            KitProbe.Move(p, "Physics", -1);
            yield return Wait(0.7f);
            Check("Physics Off fixes it again, with a record", couch.IsValid && couch.IsFixed && Overlay.Changes.Count == before, $"valid {couch.IsValid}, fixed {couch.IsFixed}, {Statuses()}");
            KitProbe.ClickClose(p);
            yield return Wait(0.8f);
            Check("Close shuts the window", KitProbe.Window(p) == null);
            FurnitureWindow.Open(p, Couch());
            yield return Wait(0.8f);
            bool again = KitProbe.Window(p) != null;
            KitProbe.Back(p);
            yield return Wait(0.8f);
            Check("B (Esc) shuts it too", again && KitProbe.Window(p) == null, $"opened {again}");
        }

        private IEnumerator SplitPart()
        {
            var ready = new Outcome();
            yield return Ready(ready);
            if (!ready.Ok) yield break;
            var joined = new Outcome();
            yield return JoinLocalPlayer(joined);
            if (!joined.Ok) { Check("split-screen: a second local player joins", false, ViewportRects()); yield break; }
            yield return Wait(5f);
            var pc2 = LastJoined;
            var p2 = Player(1);
            if (p2 == null) { Check("split-screen: player 2 has local index 1", false, string.Join(", ", Net.LocalPlayers.Select(x => x.LocalIndex.ToString()).ToArray())); yield break; }
            var one = new Outcome();
            yield return StandBy("split-screen, player 1", one);
            var pc = LocalPc();
            var p = Player(0);
            var centre = Box(Couch().GameObject).center;
            var second = PointingStand(Couch().GameObject, pc.GetPlayerTransform().position);
            if (second == null) { Check("split-screen: there is a second place by the couch", false); yield break; }
            pc2.GetPlayerCharacter().SetPlayerPositionAndRotation(second.Value + Vector3.up * 0.15f, Quaternion.LookRotation(Flat(centre - second.Value)), true);
            yield return Wait(2f);
            Face(1, centre);
            FurnitureWindow.Open(p2, Couch());
            yield return Wait(1f);
            bool own = KitProbe.Window(p2) != null && KitProbe.Window(p) == null;
            FurnitureWindow.Open(p, Couch());
            yield return Wait(1f);
            var rows = KitProbe.Rows(p2);
            Check("split-screen: each player gets a window of their own on the same couch, and its rows fit", own && KitProbe.Window(p) != null && KitProbe.Window(p2) != null && Fit(rows),
                $"player 2 alone {own}, both {KitProbe.Window(p) != null}/{KitProbe.Window(p2) != null}; {Fits(rows)}");
            yield return Shot("split-windows");
            KitProbe.Focus(p, "Physics");
            KitProbe.Focus(p2, "Colour");
            yield return Wait(0.3f);
            // "Colour" opens the colour window, so the colour is set directly. Both windows are then built anew, as after a
            // change made in one of them, which is what gives 'Original look' something to clear.
            bool set = Overlay.SetColour(Couch(), 1, "white");
            FurnitureWindow.RefreshAll();
            yield return Wait(0.8f);
            Check("split-screen: a colour goes on with both windows open, and each cursor stays on its own row",
                set && Is(Couch(), "white") && KitProbe.Window(p) != null && KitProbe.Window(p2) != null
                    && Row(p, "Physics")?.Focused == true && Row(p2, "Colour")?.Focused == true,
                $"set {set}, painted '{Painted(Couch()) ?? "-"}'; player 1: {Rows(p)} (on Physics {Row(p, "Physics")?.Focused}); player 2: {Rows(p2)} (on Colour {Row(p2, "Colour")?.Focused})");
            KitProbe.Press(p2, "Original look");
            yield return Wait(0.8f);
            KitProbe.Move(p2, "Physics", 1);
            yield return Wait(0.8f);
            var seen = KitProbe.Rows(p).FirstOrDefault(r => r.Label == "Physics")?.Value;
            Check("split-screen: player 2's change shows in player 1's window", seen == KitProbe.On && !Couch().IsFixed, $"player 1 reads '{seen}', fixed {Couch().IsFixed}");
            KitProbe.Window(p)?.Close();
            KitProbe.Window(p2)?.Close();
            ModMenu.Open(p2);
            yield return Wait(0.8f);
            KitProbe.OpenEntry(p2, "Furniture");
            yield return Wait(0.5f);
            KitProbe.Press(p2, $"Your changes ({Overlay.ChangeCount})");
            yield return Wait(0.6f);
            Check("split-screen: player 2's list fits", KitProbe.Rows(p2).Any(r => r.Kind == "item") && Fit(KitProbe.Rows(p2)), $"{Rows(p2)}; {Fits(KitProbe.Rows(p2))}");
            yield return Shot("split-list");
            ModMenu.Close(p2);
            var dropped = new Outcome();
            yield return DropLocalPlayer(dropped, pc2);
            yield return Wait(1f);
        }

        private IEnumerator DeletePart()
        {
            var reached = new Outcome();
            yield return StandBy("before Delete", reached);
            var p = Player(0);
            var pc = LocalPc();
            var couch = Couch();
            if (p == null || couch == null) yield break;
            FurnitureWindow.Open(p, couch);
            yield return Wait(1f);
            if (KitProbe.Window(p) == null) { Check("the window opens for Delete", false, $"stood by {reached.Ok}"); yield break; }
            var middle = Box(couch.GameObject);
            // One thing goes at once: undo brings it back.
            bool deletePressed = KitProbe.Press(p, "Delete");
            yield return Wait(1f);
            bool asked = PromptButton(DeleteQuestion.Keep) != null;
            var feed = NotifyFeed(pc);
            Check("Delete removes the couch without asking, closes the window and says where to put it back",
                deletePressed && !asked && !couch.IsValid && KitProbe.Window(p) == null && feed.Contains($"Deleted {NameNow("Couch 2")}. Put it back under Settings.") && Overlay.Changes.Any(c => c.Deleted),
                $"deletePressed {deletePressed}, asked {asked}, couch there {couch.IsValid}, window {KitProbe.Window(p) != null}, feed [{string.Join("; ", feed.ToArray())}], {Statuses()}");
            yield return Shot("deleted");

            // ---- a player stands in its place: refused, said so, and the record stays ----
            yield return PlaceUp(new Vector3(middle.center.x, middle.min.y, middle.center.z), middle.center + Vector3.forward);
            yield return OpenDeleted(p);
            bool pressed = KitProbe.Press(p, "Put back");
            var seen = new Outcome();
            yield return Seeing("Something is in the way. Move it and try again.", seen, 1.5f);   // the couch is tried first
            Check("'Put back' with the player in its place says so and keeps the record",
                pressed && seen.Ok && Couch() == null && Overlay.Changes.Any(c => c.Deleted),
                $"pressed {pressed}, line seen {seen.Ok}, then '{NotifyText(pc, "Upper center")}', couch {Couch() != null}, player at {pc.GetPlayerTransform().position:F2}, {Statuses()}; {Rows(p)}");
            yield return Shot("put-back-blocked");
            ModMenu.Close(p);
            yield return Wait(0.5f);

            yield return PlaceUp(_lastStand, middle.center);
            yield return OpenDeleted(p);
            pressed = KitProbe.Press(p, "Put back");
            yield return WaitFor(() => Couch() != null && !Overlay.Changes.Any(c => c.Deleted), 25f);
            yield return Wait(1f);
            Check("'Put back' brings the couch back, and the page says so", pressed && Couch() != null && !Overlay.Changes.Any(c => c.Deleted) && Infos(p).Contains($"{NameNow("Couch 2")} is back in its own place."),
                $"pressed {pressed}, couch {Couch() != null}, shows '{NotifyText(pc, "Upper center")}', '{Infos(p)}', {Statuses()}; {Rows(p)}");
            yield return Shot("put-back");
            ModMenu.Close(p);
        }

        // The game's prompt labels are TextMeshPro.
        private static bool Says(UnityEngine.UI.Button button, string text) =>
            button.GetComponentsInChildren<TMPro.TMP_Text>().Any(t => t.text == text)
                || button.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text == text);

        /// <summary>The button with this text in a prompt that's showing, or null.</summary>
        private static UnityEngine.UI.Button PromptButton(string text) =>
            UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Button>().FirstOrDefault(b => b.isActiveAndEnabled && Says(b, text));

        // The game's prompt buttons start switched off and come on 0.3 s of game time later, which in long frames is more
        // than that in real time. A click before then closes the prompt with no answer.
        private static IEnumerator PromptReady(UnityEngine.UI.Button b) => WaitFor(() => b == null || b.interactable, 10f);

        /// <summary>
        /// Answers the Delete question in the game's own prompt. Ok when it showed with "Keep it" first and "Delete" beside
        /// it; then the one asked for is clicked, or with <paramref name="back"/> that player presses B instead (also as the
        /// fly camera's Back while they're building) and the prompt has to go. When it can't be answered, whatever prompt is up is closed, so one miss
        /// doesn't leave it over the rest of the run.
        /// </summary>
        private static IEnumerator AnswerDelete(bool delete, Outcome result, string shot = null, ModPlayer back = null)
        {
            result.Ok = false;
            UnityEngine.UI.Button keep = null;
            yield return WaitFor(() => (keep = PromptButton(DeleteQuestion.Keep)) != null, 5f);
            if (keep == null) { result.Detail = "no prompt"; yield return ClosePrompts(); yield break; }
            var row = keep.transform.parent.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b => b.isActiveAndEnabled).ToList();
            var yes = row.FirstOrDefault(b => Says(b, DeleteQuestion.Yes));
            if (yes == null) { result.Detail = "no Delete beside Keep it"; yield return ClosePrompts(); yield break; }
            result.Ok = row.Count == 2 && Says(row[0], DeleteQuestion.Keep);
            result.Detail = $"{row.Count} buttons, first is Keep it {Says(row[0], DeleteQuestion.Keep)}";
            yield return Wait(0.5f);   // the game's buttons ignore clicks for a moment
            if (shot != null) yield return Shot(shot);
            if (back == null)
            {
                var chosen = delete ? yes : keep;
                yield return PromptReady(chosen);
                if (chosen == null || !chosen.interactable)
                {
                    result.Ok = false;
                    result.Detail += ", the button never became pressable";
                    yield return ClosePrompts();
                    yield break;
                }
                chosen.onClick.Invoke();
            }
            else
            {
                yield return null;   // the toolkit reads the fed button in this frame's LateUpdate
                KitProbe.FeedPad(back, "B");
                if (Flying(back)) KitProbe.FlyPress(back, ModFlyButton.Back);
            }
            yield return Wait(1f);
            if (back != null && PromptButton(DeleteQuestion.Keep) != null)
            {
                result.Ok = false;
                result.Detail += ", still up after B";
                yield return ClosePrompts();
            }
        }

        private static IEnumerator ClosePrompts()
        {
            foreach (var prompt in UnityEngine.Object.FindObjectsOfType<UIPlayerBasedPromptBasicPrompt>().Where(x => x.IsShowing()))
            {
                Info("closing the prompt that's still up");
                prompt.HidePrompt();
            }
            yield return Wait(1f);
        }

        /// <summary>The Tab menu at the deleted couch's own page. Both couches are "Couch 2", so it goes by the help line.</summary>
        private static IEnumerator OpenDeleted(ModPlayer p)
        {
            yield return OpenFurniture(p);
            KitProbe.Press(p, $"Your changes ({Overlay.ChangeCount})");
            yield return Wait(0.6f);
            var first = KitProbe.Rows(p).FirstOrDefault(r => r.Label == NameNow("Couch 2"));
            Check("the deleted couch is the nearest 'Couch 2' in the list, marked Deleted", first != null && first.Help == "Deleted", $"{Rows(p)}; help '{first?.Help}'");
            KitProbe.Press(p, NameNow("Couch 2"));
            yield return Wait(0.6f);
        }
    }
}
