// Run D, what sections 7 to 9 share: poses read from the file and from the live things, the X window and the game's
// prompts by their words, the game's own things put back, and the scenes of 7 and 8 that 9 loads again.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>One record's thing: as the file has it and as it stands.</summary>
        private sealed class RundPose
        {
            internal string Id, Name;
            internal Vector3 Pos, Live;
            internal Quaternion Rot, LiveRot;
            internal bool Made;
            /// <summary>Measured after settling, to 0.5 m: a car, a loose thing.</summary>
            internal bool Car, Loose;
        }

        private static ModWorldObject RundLive(string id)
        {
            var shape = RunaBuilt().Get(id);
            if (shape != null && shape.IsValid) return shape;
            return NewOnes().Concat(ModWorldObjects.All).FirstOrDefault(o => o.IsValid && Overlay.IdFor(o) == id);
        }

        // A thing with a body is read from the body unless drawn: between two physics steps Unity draws one that was just put
        // somewhere on the way there.
        private List<RundPose> RundPoses(IEnumerable<string> ids, bool drawn = false)
        {
            _store.Flush();
            var records = RunaRecords().ToDictionary(r => r.Id);
            var poses = new List<RundPose>();
            foreach (var id in ids)
            {
                records.TryGetValue(id, out var r);
                var o = RundLive(id);
                var pose = new RundPose { Id = id, Name = r?.Name ?? id };
                if (r?.Pos != null) pose.Pos = RundPoint(r.Pos);
                if (r?.Rot != null) pose.Rot = RundRot(r.Rot);
                if (o != null)
                {
                    pose.Made = true;
                    var body = drawn ? null : o.GameObject.GetComponent<Rigidbody>();
                    pose.Live = body != null ? body.position : o.GameObject.transform.position;
                    pose.LiveRot = body != null ? body.rotation : o.GameObject.transform.rotation;
                    pose.Car = o.IsVehicle;
                    pose.Loose = !o.IsVehicle && r != null && r.Physics == true;
                }
                poses.Add(pose);
            }
            return poses;
        }

        /// <summary>The same poses with the whole turned about the upright and carried from one point to another.</summary>
        private static List<RundPose> RundCarried(IEnumerable<RundPose> from, Vector3 pivot, Vector3 to, float degrees)
        {
            var spin = Quaternion.Euler(0f, degrees, 0f);
            return from.Select(p => new RundPose
            {
                Id = p.Id, Name = p.Name, Car = p.Car, Loose = p.Loose, Made = p.Made,
                Pos = to + spin * ((p.Car || p.Loose ? p.Live : p.Pos) - pivot), Rot = spin * (p.Car || p.Loose ? p.LiveRot : p.Rot),
                Live = to + spin * (p.Live - pivot), LiveRot = spin * p.LiveRot,
            }).ToList();
        }

        /// <summary>
        /// Every pose as wanted: record and live thing within 1 mm and 0.1 degrees. A car's record is exact and it is within 1.5 m as it stands; a
        /// loose thing's record is exact and the thing within 0.5 m. A loose thing that was within 12 m (flat) of
        /// <paramref name="wreck"/>, where a real wreck lay, may have rolled: how far is logged, its record stays exact.
        /// </summary>
        private void RundCompare(string what, IList<RundPose> wanted, Vector3? wreck = null, bool drawn = false)
        {
            var now = RundPoses(wanted.Select(w => w.Id), drawn).ToDictionary(p => p.Id);
            var wrong = new List<string>();
            float most = 0f, mostTurn = 0f;
            foreach (var w in wanted)
            {
                var n = now[w.Id];
                if (!n.Made) { wrong.Add(n.Name + " isn't there"); continue; }
                // Not there when it was noted (a car being made again): only its record can be compared.
                if (!w.Made)
                {
                    if (Vector3.Distance(n.Pos, w.Pos) > 0.001f) wrong.Add($"{n.Name}: record {Vector3.Distance(n.Pos, w.Pos) * 1000f:F1} mm off");
                    continue;
                }
                if (w.Car)
                {
                    float far = Vector3.Distance(n.Live, w.Live), written = Vector3.Distance(n.Pos, w.Pos);
                    if (far > 1.5f || written > 0.001f) wrong.Add($"{n.Name} {far:F2} m off, its record {written * 1000f:F1} mm");
                    continue;
                }
                float off = Vector3.Distance(n.Pos, w.Pos), turn = Quaternion.Angle(n.Rot, w.Rot);
                float liveOff = Vector3.Distance(n.Live, w.Live), liveTurn = Quaternion.Angle(n.LiveRot, w.LiveRot);
                if (!w.Loose) { off = Mathf.Max(off, liveOff); turn = Mathf.Max(turn, liveTurn); }
                most = Mathf.Max(most, off);
                mostTurn = Mathf.Max(mostTurn, turn);
                // One line per thing, however many ways it is wrong.
                bool strayed = w.Loose && liveOff > 0.5f;
                if (strayed && wreck != null && Flat2(w.Live, wreck.Value) <= 12f)
                {
                    Info($"[rund] {what}: {n.Name}, loose and {Flat2(w.Live, wreck.Value):F1} m from the wreck's place, lies {liveOff:F2} m from where it was");
                    strayed = false;
                }
                if (strayed || off > 0.001f || turn > 0.1f)
                    wrong.Add($"{n.Name} {off * 1000f:F1} mm, {turn:F2} deg" + (strayed ? $", (loose) {liveOff:F2} m off" : ""));
            }
            Check(what, wanted.Count > 0 && wrong.Count == 0,
                $"{wanted.Count} things, {wrong.Count} wrong (worst {most * 1000f:F2} mm, {mostTurn:F2} deg): {string.Join(", ", wrong.Take(6).ToArray())}");
        }

        // ------------------------------------------------------------------ pointing, windows, prompts

        /// <summary>The camera 4 m or so from <paramref name="aim"/>, away from <paramref name="middle"/> and above, then X.</summary>
        private IEnumerator RundChange(ModPlayer p, Vector3 aim, Vector3 middle, float high, string what, Outcome result)
        {
            result.Ok = false;
            KitProbe.Window(p)?.Close();
            yield return Frames(5);
            yield return RundView(p, aim, middle, high);
            yield return Wait(0.5f);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return RunaWait(() => KitProbe.Window(p) != null, 5f, "the window of " + what);
            yield return Wait(0.5f);
            result.Ok = KitProbe.Window(p) != null;
            result.Detail = result.Ok ? KitProbe.Window(p).Title : "no window; " + (NotifyText(LocalPc(), "Upper center") ?? "nothing said");
            if (!result.Ok) Check($"{what}: X opens its window", false, result.Detail);
        }

        private bool RundPressRow(ModPlayer p, string label, string what)
        {
            var row = KitProbe.Rows(p).FirstOrDefault(r => r.Label == label);
            bool pressed = row != null && row.Enabled && KitProbe.Press(p, label);
            if (!pressed) Check($"{what}: the row '{label}' can be pressed", false, $"window '{KitProbe.Window(p)?.Title}', {Rows(p)}");
            return pressed;
        }

        /// <summary>
        /// A prompt with exactly these answers in this order, and with <paramref name="sentence"/> on screen when given; the
        /// one numbered <paramref name="pick"/> is clicked. Else it is closed and the result is not Ok.
        /// </summary>
        private IEnumerator RundAnswerPrompt(string[] answers, int pick, Outcome result, string sentence = null, string never = null)
        {
            result.Ok = false;
            UnityEngine.UI.Button first = null;
            yield return WaitFor(() => (first = PromptButton(answers[0])) != null, 5f);
            if (first == null) { result.Detail = $"no prompt with '{answers[0]}'"; yield return ClosePrompts(); yield break; }
            int foundFrame = Time.frameCount;
            float foundAt = Time.realtimeSinceStartup;
            yield return Wait(0.5f);   // the game's buttons ignore clicks for a moment
            yield return PromptReady(first);
            if (first == null) { result.Detail = "the prompt went before it could be answered"; yield return ClosePrompts(); yield break; }
            var row = first.transform.parent.GetComponentsInChildren<UnityEngine.UI.Button>().Where(b => b.isActiveAndEnabled).ToList();
            bool words = row.Count == answers.Length && Enumerable.Range(0, answers.Length).All(i => Says(row[i], answers[i]));
            var texts = UnityEngine.Object.FindObjectsOfType<TMPro.TMP_Text>().Where(t => t.isActiveAndEnabled).Select(t => t.text).ToList();
            bool said = (sentence == null || texts.Any(t => t.Contains(sentence))) && (never == null || !texts.Any(t => t.Contains(never)));
            result.Ok = words && said;
            result.Detail = $"{row.Count} buttons, answers as expected {words}, text '{sentence}' shown {said}";
            if (!result.Ok) { yield return ClosePrompts(); yield break; }
            var chosen = row[pick];
            yield return PromptReady(chosen);
            if (chosen == null || !chosen.interactable)
            {
                result.Ok = false;
                result.Detail += ", the button never became pressable";
                yield return ClosePrompts();
                yield break;
            }
            result.Detail += $", clicked {Time.frameCount - foundFrame} frames and {(Time.realtimeSinceStartup - foundAt) * 1000f:F0} ms after it was found, "
                + $"maximumDeltaTime {Time.maximumDeltaTime * 1000f:F1} ms";
            chosen.onClick.Invoke();
            yield return Wait(1.5f);
            result.Detail += $", banner '{NotifyText(LocalPc(), "Upper center") ?? ""}'";
        }

        // ------------------------------------------------------------------ the game's own things

        private sealed class RundGame
        {
            internal string Prefab, Name, Id;
            internal Vector3 At;
            internal Quaternion Rot;
        }

        private readonly List<RundGame> _rundGames = new List<RundGame>();

        private static ModWorldObject RundGameObject(RundGame g) => ModWorldObjects.All
            .Where(o => o.IsValid && !o.IsSpawned && o.Origin.PrefabId == g.Prefab && Vector3.Distance(o.Origin.Position, g.At) < 0.05f)
            .FirstOrDefault();

        /// <summary>Noted before it's touched, so that it is put back however the section ends.</summary>
        private RundGame RundNoteGame(ModWorldObject o)
        {
            var g = new RundGame { Prefab = o.Origin.PrefabId, Name = Overlay.NameOf(o), At = o.Origin.Position, Rot = o.Origin.Rotation };
            _rundGames.Add(g);
            return g;
        }

        /// <summary>Before the file is emptied: what was moved or deleted of the game's own goes back to its place.</summary>
        private IEnumerator RundPutBack(int n)
        {
            yield return ClosePrompts();
            if (_rundGames.Count == 0) yield break;
            var p = Player(0);
            foreach (var g in _rundGames.ToList())
            {
                var there = new Outcome();
                yield return Travel(g.At.x, g.At.z - 6f, () => Ground(g.At.x, g.At.z - 6f), there);
                var change = g.Id == null ? null : Overlay.Changes.FirstOrDefault(c => c.Id == g.Id);
                if (change != null && change.Deleted)
                {
                    Overlay.Restore(change, p);
                    yield return RunaWait(() => RundGameObject(g) != null, 30f, g.Name + " to come back");
                }
                var o = RundGameObject(g);
                if (o != null && Vector3.Distance(o.GameObject.transform.position, g.At) > 0.02f)
                {
                    o.Hold();
                    var moved = new Outcome();
                    yield return RunaMove(o, g.At, g.Rot, p, moved);
                    g.Id = Overlay.IdFor(o) ?? g.Id;   // the record may be a new one
                }
                change = g.Id == null ? null : Overlay.Changes.FirstOrDefault(c => c.Id == g.Id);
                if (change != null) Overlay.Restore(change, p);
                yield return Wait(1f);
                o = RundGameObject(g);
                bool home = o != null && Vector3.Distance(o.GameObject.transform.position, g.At) <= 0.1f;
                Check($"rund {n}: the game's own {g.Name} is back where the game had it", home, Named(o));
                if (home) _rundGames.Remove(g);
            }
        }

        // ------------------------------------------------------------------ scenes for section 9

        private sealed class RundScene
        {
            internal string Text;
            internal Vector3 Site;
            internal bool Sea;             // on the site at sea, with its decks in the text
            internal List<RundPose> Poses;
            internal string LeaningId;
            internal List<RundGame> Games;   // the game's own things the text moves, to be put back after loading it
        }

        private readonly Dictionary<int, RundScene> _rundScenes = new Dictionary<int, RundScene>();

        private void RundKeep(int section, Vector3 site, IEnumerable<string> ids, string leaning = null)
        {
            var poses = RundPoses(ids);
            var games = _rundGames.Where(g => g.Id != null && poses.Any(x => x.Id == g.Id))
                .Select(g => new RundGame { Prefab = g.Prefab, Name = g.Name, Id = g.Id, At = g.At, Rot = g.Rot }).ToList();
            _rundScenes[section] = new RundScene { Text = FileText(), Site = site, Poses = poses, LeaningId = leaning, Games = games };
        }

        // By key: the menu's names change. A Black Table Lamp, a Beach Hut Chair and Table, a White Corner Sofa Piece (2 m,
        // one colour part), a Red Wooden Bench Sofa (two) and the Hatchback.
        private const string RundTableLamp = "2ed1d52cf8a4483498059331f9d22aa0", RundHutChair = "dcf0a5cddaeb7de48b3e9ea37dde583e",
            RundHutTable = "1dcf22f19ab66f84b9188515fa768fa2", RundCornerSofa = "d815fa1c62f9432459da55d90db48cae",
            RundBenchSofa = "c917baee29583b143ae18fc12c06c700", RundHatchback = "bc198c83894aae641944afcfa1591689";

        /// <summary>The thing with this key, while the menu offers it and the game knows it; else null.</summary>
        private static CatalogueItem RundByKey(string key) => RunaItems().FirstOrDefault(i => i.Key == key && ModWorldObjects.IsKnown(i.Key));
    }
}
