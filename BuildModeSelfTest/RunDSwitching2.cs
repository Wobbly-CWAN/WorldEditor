// s:buttons, what is kept: save and load and leaving the world, streaming, undo. Each part plants its own things.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using MapOverlay;
using ModdingToolkit;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static readonly (string Id, string Key, float X, float Z)[] KeptThings =
        {
            ("sw-a", HotButton, -10f, -12f), ("sw-g", PoshGate2, -10f, -28f),
        };

        private static readonly string[] KeptTargets = { "sw-g", "sw-lamp" };

        // Back beside the open ground, on foot: a part before may have left the player anywhere, or flying.
        private IEnumerator SwHome(Outcome result)
        {
            yield return RunaField(result);
            if (result.Ok) yield return DoorOnFoot();
        }

        // Stands, not in a hand, and has its scripts.
        private IEnumerator SwPlaced(string what, IEnumerable<string> ids, Outcome result)
        {
            var all = ids.ToArray();
            yield return RunaWait(() => all.All(i => RundLive(i) is ModWorldObject o && !o.IsHeld
                && (i == "sw-lamp" || Overlay.KindOf(i) == null || Overlay.KindOf(i).Kind == SwitchHow.None || SwThing(i) != null)), 45f, what, result);
            if (!result.Ok) Check($"{what}: the things stand, with their scripts", false, string.Join(", ", all.Where(i => RundLive(i) == null).ToArray()));
        }

        private static Dictionary<string, bool> SwWant(IEnumerable<string> ids) => ids.ToDictionary(i => i, i => Switches.IsOn(i));

        // What the things themselves show, waited for.
        private IEnumerator SwShows(string what, Dictionary<string, bool> want, float seconds = 20f)
        {
            // Our lamp is a shape, which SwLive doesn't look among.
            Func<KeyValuePair<string, bool>, bool> right = w => (w.Key == "sw-lamp" || SwLive(w.Key) != null) && SwIs(w.Key, SwThing(w.Key), w.Value);
            var done = new Outcome();
            yield return Until(() => want.All(right), seconds, done);
            Check(what, done.Ok && want.All(w => Switches.IsOn(w.Key) == w.Value), string.Join(", ", want.Select(w =>
                $"{w.Key} {(right(w) ? "shows" : "doesn't show")} {(w.Value ? "on" : "off")}, state {(Switches.IsOn(w.Key) ? "on" : "off")}").ToArray()));
        }

        // One real press of sw-a: one event, and every target goes over.
        private IEnumerator SwOnePress(string what, string[] targets)
        {
            var want = targets.ToDictionary(t => t, t => !Switches.IsOn(t));
            int before = Presses("sw-a");
            var did = new Outcome();
            yield return SwPress("sw-a", did);
            if (!did.Ok) { Check($"{what}: the button is pressed", false, did.Detail); yield break; }
            yield return SwShows($"{what}: the press switches", want);
            yield return Wait(3f);
            Check($"{what}: one press is one press", Presses("sw-a") == before + 1, $"{Presses("sw-a") - before}");
        }

        // The button, the gate and a lamp, connected, both switched on by one press.
        private IEnumerator SwKeptYard(string what, Outcome result)
        {
            result.Ok = false;
            var home = new Outcome();
            yield return SwHome(home);
            if (!home.Ok) yield break;
            yield return SwYard(KeptThings, true, home);
            if (!home.Ok) yield break;
            yield return SwPlaced(what, KeptTargets.Concat(new[] { "sw-a" }), home);
            if (!home.Ok) yield break;
            Check($"{what}: the lines are made", Overlay.SetLinks("sw-a", KeptTargets, Player(0)));
            yield return Wait(2f);
            yield return SwOnePress(what + ", at first", KeptTargets);
            _store.Flush();
            result.Ok = true;
        }

        private void SwRecordKept(string what, Dictionary<string, bool> want)
        {
            var links = RunaItem("sw-a")?.Links;
            Check($"{what}: the file has the lines and the states", links != null && links.SequenceEqual(KeptTargets)
                && want.All(w => Switches.IsOn(w.Key) == w.Value), $"links {(links == null ? "none" : string.Join(" ", links))}, "
                + string.Join(", ", want.Select(w => $"{w.Key} {(Switches.IsOn(w.Key) ? "on" : "off")}").ToArray()));
        }

        private static List<object> SwAllHooks()
        {
            var entries = (IDictionary)typeof(Overlay).Assembly.GetType("MapOverlay.Linked").GetField("Entries",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).GetValue(null);
            return entries.Values.Cast<object>().SelectMany(e => ((IEnumerable)e.GetType().GetField("Hooks", Inner).GetValue(e)).Cast<object>()).ToList();
        }

        private bool _swWatching;
        private int _swLeast;

        private IEnumerator SwWatchCount()
        {
            while (_swWatching)
            {
                _swLeast = Math.Min(_swLeast, Linked.Count);
                yield return null;
            }
        }

        private IEnumerator SwSaved()
        {
            const string what = "rund buttons, save and load";
            var ok = new Outcome();
            yield return SwKeptYard(what, ok);
            if (!ok.Ok) yield break;
            var want = SwWant(KeptTargets);
            int count = Linked.Count;
            var hooks = SwAllHooks();
            Check("rund buttons, leaving the world: there is something to leave behind", count > 0 && hooks.Count > 0, $"{count} entries, {hooks.Count} hooks");
            (_swWatching, _swLeast) = (true, int.MaxValue);
            StartCoroutine(SwWatchCount());
            try { yield return RundWorldAgain(ok); }
            finally { _swWatching = false; }
            int live = hooks.Count(h => Equals(Member(h, "Active"), true));
            Check("rund buttons, leaving the world: no entries are left", _swLeast == 0, $"fewest {_swLeast} of {count}");
            Check("rund buttons, leaving the world: no old hook is on", live == 0, $"{live} of {hooks.Count}");
            if (!ok.Ok) { Check($"{what}: the world is loaded again", false, ok.Detail); yield break; }
            SwRecordKept(what, want);
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what, KeptTargets.Concat(new[] { "sw-a" }), ok);
            if (!ok.Ok) yield break;
            yield return SwShows($"{what}: the things come back as they were", want);
            int before = Presses("sw-a");
            yield return Wait(16f);
            yield return SwShows($"{what}: loading flips nothing", want, 1f);
            Check($"{what}: loading presses nothing", Presses("sw-a") == before, $"{Presses("sw-a") - before}");
            yield return SwOnePress(what + ", loaded", KeptTargets);
            _swDone = true;
        }

        // There and back to beyond where things are kept: true when every one of them was taken away.
        private IEnumerator SwAwayAndBack(string what, string[] ids, Action away, Outcome result)
        {
            result.Ok = false;
            var went = new Outcome();
            yield return Travel(CouchAt.x, CouchAt.z, () => Ground(CouchAt.x, CouchAt.z), went);
            float far = Vector3.Distance(Flat2D(Hips()), Flat2D(_field));
            var gone = new Outcome();
            if (went.Ok) yield return Until(() => ids.All(i => RundLive(i) == null), 40f, gone);
            Check($"{what}: {far:F0} m away everything is taken away", gone.Ok && far >= 200f,
                went.Ok ? $"{ids.Count(i => RundLive(i) != null)} still there" : went.Detail);
            if (gone.Ok) away?.Invoke();
            var back = new Outcome();
            yield return SwHome(back);
            if (!back.Ok) yield break;
            yield return SwPlaced(what, ids, back);
            result.Ok = gone.Ok && back.Ok;
        }

        private IEnumerator SwStreamed()
        {
            const string what = "rund buttons, streaming";
            var ok = new Outcome();
            yield return SwKeptYard(what, ok);
            if (!ok.Ok) yield break;
            var want = SwWant(KeptTargets);
            Check($"{what}: the gate stands open when it goes", SwThing("sw-g") is GameThing g && g.State() == 1);
            int before = Presses("sw-a");
            yield return SwAwayAndBack(what, new[] { "sw-a", "sw-g", "sw-lamp" }, () => SwRecordKept(what + ", away", want), ok);
            if (!ok.Ok) yield break;
            yield return SwShows($"{what}: the open gate and the lamp come back as they were", want);
            yield return Wait(16f);
            yield return SwShows($"{what}: coming back flips nothing", want, 1f);
            Check($"{what}: coming back presses nothing", Presses("sw-a") == before, $"{Presses("sw-a") - before}");
            yield return SwOnePress(what + ", back", KeptTargets);
            _swDone = true;
        }

        // Undo and redo of lines made, lines cut, a deleted target and a button put down by hand beside a door.
        private IEnumerator SwUndone()
        {
            const string what = "rund buttons, undo";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            yield return SwYard(KeptThings, true, ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what, KeptTargets.Concat(new[] { "sw-a" }), ok);
            if (!ok.Ok) yield break;
            var p = Player(0);
            string Lines() => Overlay.Links("sw-a") is string[] l ? "[" + string.Join(" ", l) + "]" : "never connected";
            bool Has(params string[] ids) => Overlay.Links("sw-a") is string[] l && l.SequenceEqual(ids);
            IEnumerator Step(bool undo, string after, Func<bool> right)
            {
                var done = new Outcome();
                yield return RunaStep(p, undo, done);
                yield return Wait(2f);
                Check($"{what}: {(undo ? "undo" : "redo")} {after}", done.Ok && right(), $"{done.Detail}; {Lines()}");
            }

            Check($"{what}: the line is made", Overlay.SetLinks("sw-a", new[] { "sw-g" }, p) && Has("sw-g"), Lines());
            yield return Step(true, "takes the line away", () => Overlay.Links("sw-a") == null);
            yield return Step(false, "brings the line back", () => Has("sw-g"));
            Check($"{what}: the line is cut", Overlay.SetLinks("sw-a", new string[0], p) && Has(), Lines());
            yield return Step(true, "of the cut brings the line back", () => Has("sw-g"));
            yield return Step(false, "cuts again", () => Has());
            yield return Step(true, "once more has the line", () => Has("sw-g"));

            var gate = SwLive("sw-g");
            bool gone = false;
            if (gate != null) using (Overlay.Step(p, "Gate deleted")) gone = Overlay.Delete(gate);
            yield return Wait(3f);
            Check($"{what}: the gate is deleted and the button has nothing", gone && RunaItem("sw-g") == null && Overlay.LiveLinks("sw-a").Length == 0, $"{gone}; {Lines()}");
            yield return Step(true, "brings the gate back with its line", () => RunaItem("sw-g") != null && Overlay.LiveLinks("sw-a").SequenceEqual(new[] { "sw-g" }));
            yield return SwPlaced(what + ", the gate again", new[] { "sw-g" }, ok);
            if (!ok.Ok) yield break;
            yield return Wait(16f);
            yield return SwOnePress(what + ", after it", new[] { "sw-g" });

            // By hand, beside a gate that stands.
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            yield return SwYard(new[] { ("sw-near", PoshGate2, 0f, 14f) }, false, ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what + ", by hand", new[] { "sw-near" }, ok);
            if (!ok.Ok) yield break;
            yield return RunaField(ok);
            if (!ok.Ok) yield break;
            var item = RunaItems().FirstOrDefault(i => i.Key == HotButton);
            Check($"{what}, by hand: the Build menu has the button", item != null);
            if (item == null) yield break;
            bool again = BuildMode.NoAgain;
            BuildMode.NoAgain = true;
            var before = RunaIds();
            try
            {
                yield return RunaPick(p, item);
                if (BuildMode.HeldBy(p) == null) { Check($"{what}, by hand: the button is carried", false, RundWhy(p)); yield break; }
                yield return PutNew(p, OnGround(_field + new Vector3(0f, 0f, 9f)));
                yield return Wait(2f);
            }
            finally { BuildMode.NoAgain = again; }
            var added = RunaIds().Where(i => !before.Contains(i)).ToList();
            var made = added.Count == 1 ? added[0] : null;
            Check($"{what}, by hand: the button is put down", made != null, $"{added.Count} new, '{NotifyText(LocalPc(), "Upper center")}'");
            if (made == null) { if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back); yield break; }
            bool Connected() => Overlay.Links(made)?.SequenceEqual(new[] { "sw-near" }) == true;
            Check($"{what}, by hand: it connected itself to the gate", Connected(), string.Join(" ", Overlay.Links(made) ?? new[] { "none" }));
            var step = new Outcome();
            yield return RunaStep(p, true, step);
            yield return Wait(2f);
            Check($"{what}, by hand: one undo takes button and line", step.Ok && RunaItem(made) == null, step.Detail);
            yield return RunaStep(p, false, step);
            yield return Wait(2f);
            Check($"{what}, by hand: one redo brings both", step.Ok && RunaItem(made) != null && Connected(), step.Detail);
            _swDone = true;
        }

        // A laser just in front of sliding doors, turned along the leaf and connected to them: one walk through, one switch.
        private IEnumerator SwLaserDoorway()
        {
            const string what = "rund buttons, laser in a doorway";
            var ok = new Outcome();
            yield return SwHome(ok);
            if (!ok.Ok) yield break;
            // The door first, alone: its doorway says where the laser goes.
            yield return SwYard(new[] { ("sw-d", SlidingDoors, 0f, -24f) }, false, ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what, new[] { "sw-d" }, ok);
            if (!ok.Ok) yield break;
            var spots = SwDoorway("sw-d", out var through);
            var kind = Overlay.KindOf("sw-d");
            var trigger = GameFields.Trigger(SwitchKinds.Find(LaserWire)?.Key ?? LaserWire);
            var leaves = GameFields.Doorway(kind.Key);
            if (spots == null || trigger == null || !Overlay.RecordPose("sw-d", out var pos, out var rot))
            {
                Check($"{what}: the doorway and the laser's box are known", false, $"doorway {spots != null}, laser box {trigger != null}");
                yield break;
            }
            var middle = Vector3.zero;
            foreach (var l in leaves) middle += l.Centre / leaves.Length;
            middle = pos + rot * middle;
            var box = trigger[0];
            var own = Flat(box.Turn * (box.Half.x < box.Half.z ? Vector3.right : Vector3.forward));
            float yaw = Vector3.SignedAngle(own, through, Vector3.up);
            var turn = Quaternion.Euler(0f, yaw, 0f);
            // In front of the leaves: their own half thickness and 0.15 m.
            float thick = leaves.Max(l => Mathf.Min(l.Half.x, l.Half.z));
            var at = middle + through * (thick + 0.15f) - turn * box.Centre;
            at.y = OnGround(middle + through * 2f).y;
            var records = new System.Text.StringBuilder(RunaLine("sw-d", SlidingDoors, "sw-d", OnGround(_field + new Vector3(0f, 0f, -24f))));
            records.Append(',').Append(RunaLine("sw-beam", LaserWire, "sw-beam", at)
                .Replace("\"rot\":[0,0,0,1]", "\"rot\":[" + Numbers(turn.x, turn.y, turn.z, turn.w) + "]"));
            yield return RundPlant(what, records, ok);
            if (!ok.Ok) yield break;
            yield return SwPlaced(what, new[] { "sw-d", "sw-beam" }, ok);
            if (!ok.Ok) yield break;
            Check($"{what}: the line is made", Overlay.SetLinks("sw-beam", new[] { "sw-d" }, Player(0)));
            yield return Wait(16f);
            var door = SwThing("sw-d");
            if (door == null) { Check($"{what}: the door has its scripts", false); yield break; }
            Check($"{what}: connected, the door is shut", door.State() == 0, $"state {door.State()}");
            yield return StandUp(LocalPc(), OnGround(middle + through * 2.5f), middle);
            yield return Wait(1f);
            int before = Presses("sw-beam");
            yield return WalkTowards(middle - through * 2.5f, 8f, null, 0.5f);
            float side = Vector3.Dot(Flat2D(Hips()) - Flat2D(middle), through);
            Check($"{what}: they walk through", side < -0.5f, $"{side:F2} m from the doorway, towards the beam's side");
            yield return Wait(2f);
            Check($"{what}: one walk, one switch", Presses("sw-beam") == before + 1 && door.State() == 1, $"{Presses("sw-beam") - before} presses, state {door.State()}");
            yield return Wait(10f);
            Check($"{what}: quiet for 10 s afterwards", Presses("sw-beam") == before + 1 && door.State() == 1, $"{Presses("sw-beam") - before} presses, state {door.State()}");
            _swDone = true;
        }
    }
}
