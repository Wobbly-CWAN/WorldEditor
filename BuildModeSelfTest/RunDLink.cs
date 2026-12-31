// s:link, version 0.2.0: the lines and outlines from a button, and link mode. Buttons are fed; what's judged by eye (width,
// colour, whether the lines read by day and at night) is in the pictures "rund-link-*".
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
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
        private const string LinkDoor = "2176289d27472fa49b0d29f99ccf31b2", LinkBridge = "50fb1a694bf983447aeb8776e5b7589f",
            LinkChair = "cdd7dee5e9a7a8f4e94e511f30ce5058";

        // Where the middle of each planted thing is while it's shut, by id.
        private readonly Dictionary<string, Vector3> _linkAt = new Dictionary<string, Vector3>();

        private IEnumerator RundLinkSection()
        {
            var at = new Outcome();
            yield return RundOpenGround("link", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            Func<bool> click = Again.MiddleClick, z = Again.ZDown, ctrl = Again.CtrlDown;
            Again.MiddleClick = Again.ZDown = Again.CtrlDown = () => false;
            try
            {
                var records = new StringBuilder();
                var planted = new[] { ("ln-button", HotButton, 0f, -12f), ("ln-a", LinkDoor, -5f, -20f), ("ln-b", PoshGate2, 5f, -20f),
                    ("ln-bridge", LinkBridge, -16f, -22f), ("ln-chair", LinkChair, 3f, -12f), ("ln-c", LinkDoor, 20f, -36f) };
                foreach (var (id, key, x, zed) in planted)
                {
                    if (records.Length > 0) records.Append(',');
                    records.Append(RunaLine(id, key, id, OnGround(_field + new Vector3(x, 0f, zed))));
                }
                RundLine(records, "ln-lamp", Shapes.LampDome, OnGround(_field + new Vector3(10f, 0f, -18f)) + Vector3.up * 2f, 0f, 1f, 0.5f, 1f);
                var ready = new Outcome();
                yield return RundPlant("link", records, ready);
                if (!ready.Ok) yield break;
                yield return Wait(8f);
                _linkAt.Clear();
                foreach (var id in planted.Select(x => x.Item1).Concat(new[] { "ln-lamp" }))
                    _linkAt[id] = Overlay.LinkEnd(id) ?? Box(RundLive(id).GameObject).center;

                if (!RunDWords.OnlyLinkCost(Words))
                {
                    yield return Guard("link 1-2: the row and the clicks", LinkClicks(p), 120f);
                    yield return Guard("link 3: what doesn't work", LinkNot(p), 60f);
                    yield return Guard("link 4: an open door", LinkOpen(p), 60f);
                    yield return Guard("link 5: the other keys, and Back", LinkKeys(p), 60f);
                    yield return Guard("link 6: pointing, and the pictures", LinkPictures(p), 90f);
                    yield return Guard("link 7: a button in the hand", LinkHeld(p), 90f);
                    yield return Guard("link 8: far off", LinkFar(p), 60f);
                    yield return Guard("link 9: a second player", LinkSecond(p), 150f);
                }
                yield return Guard("link 10: cost", LinkCost(p), 90f);
            }
            finally
            {
                Again.MiddleClick = click;
                Again.ZDown = z;
                Again.CtrlDown = ctrl;
                KitProbe.ForcePad(null);
                KitProbe.Window(p)?.Close();
            }
            yield return EndCamera();
            _rundDone = true;
        }

        private static string[] LinkLinksOf() => Overlay.Links("ln-button") ?? new string[0];

        private static bool LinkAre(params string[] ids) => LinkLinksOf().OrderBy(x => x).SequenceEqual(ids.OrderBy(x => x));

        private static bool LinkOn(ModPlayer p) => BuildMode.SessionOf(p)?.Link.Button != null;

        private static string LinkSays(ModPlayer p) =>
            $"line '{RundTitle(p)}', outlined {RundOutlined(p)}, links {string.Join(" ", LinkLinksOf())}, linking {LinkOn(p)}";

        // From above and in front: the view ends on the ground, with no door behind what's looked at.
        private IEnumerator LinkLook(ModPlayer p, string id, float up = 3f, float back = 4f)
        {
            var aim = _linkAt[id];
            yield return RundCamera(p, aim + new Vector3(0f, up, back), aim, "link, " + id);
        }

        private IEnumerator LinkUse(ModPlayer p)
        {
            yield return Wait(0.6f);   // past the settling after the last press
            yield return Tap(p, ModFlyButton.Use);
            yield return Wait(0.6f);
        }

        private IEnumerator LinkRow(ModPlayer p, string value)
        {
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            var rows = KitProbe.Rows(p);
            Check($"link: the window's first row is Link with '{value}'",
                rows.Count > 0 && rows[0].Label == LinkText.Row && (rows[0].Value ?? "") == value,
                string.Join(" | ", rows.Take(4).Select(r => r.Label + "=" + r.Value)));
        }

        private IEnumerator LinkClicks(ModPlayer p)
        {
            yield return LinkLook(p, "ln-button");
            Check("link 1: pointing at an unlinked button outlines it alone, no lines",
                RundOutlined(p) == 1 && BuildMode.SessionOf(p).Link.Ends.Count == 0, LinkSays(p));
            yield return LinkRow(p, "");
            KitProbe.Press(p, LinkText.Row);
            yield return Wait(1f);
            Check("link 2: Link closes the window and asks", KitProbe.Window(p) == null && LinkOn(p) && RundTitle(p) == LinkText.Ask, LinkSays(p));

            yield return LinkLook(p, "ln-a");
            Check("link 2: a door says its name, is outlined, and nothing is changed yet",
                RundTitle(p) == Overlay.LinkName("ln-a") && RundOutlined(p) == 2 && LinkAre(), LinkSays(p));
            yield return LinkUse(p);
            Check("link 2: a click links it", LinkAre("ln-a"), LinkSays(p));
            foreach (var id in new[] { "ln-b", "ln-lamp" })
            {
                yield return LinkLook(p, id);
                yield return LinkUse(p);
            }
            Check("link 2: three linked, outlined 4", LinkAre("ln-a", "ln-b", "ln-lamp") && RundOutlined(p) == 4, LinkSays(p));
            yield return RundCamera(p, _linkAt["ln-button"] + new Vector3(0f, 7f, 10f), _linkAt["ln-button"] + new Vector3(0f, 0f, -5f), "link, the mode");
            yield return Shot("rund-link-mode");
        }

        private IEnumerator LinkNot(ModPlayer p)
        {
            foreach (var (id, line) in new[] { ("ln-chair", LinkText.No), ("ln-bridge", Overlay.WhyNotSwitched("ln-bridge")) })
            {
                var before = LinkLinksOf();
                yield return LinkLook(p, id, 4f, 3f);
                Check($"link 3: {id} says '{line}'", RundTitle(p) == line, LinkSays(p));
                yield return LinkUse(p);
                Check($"link 3: a click on {id} changes nothing", LinkAre(before) && LinkOn(p), LinkSays(p));
            }
        }

        private IEnumerator LinkOpen(ModPlayer p)
        {
            Check("link 4: the button is pressed", Overlay.Press("ln-button"));
            yield return Wait(6f);
            Check("link 4: the door is open", Switches.IsOn("ln-a"));
            // Level through the doorway.
            yield return RundCamera(p, _linkAt["ln-a"] + new Vector3(0f, 0.2f, 5f), _linkAt["ln-a"], "link, the doorway");
            var hints = AgainHints(p).Select(h => h.Text).ToArray();
            Check("link 4: through the open doorway its name, and Unlink",
                RundTitle(p) == Overlay.LinkName("ln-a") && hints.Contains(LinkText.Unlink), LinkSays(p) + ", " + string.Join(" | ", hints));
            yield return Shot("rund-link-open");
            yield return LinkUse(p);
            yield return Wait(5f);
            Check("link 4: two left, and it shuts", LinkAre("ln-b", "ln-lamp") && !Switches.IsOn("ln-a"), LinkSays(p) + $", on {Switches.IsOn("ln-a")}");
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("link 4: undo makes it three", LinkAre("ln-a", "ln-b", "ln-lamp"), LinkSays(p));
        }

        private IEnumerator LinkKeys(ModPlayer p)
        {
            yield return LinkLook(p, "ln-button");
            var before = RunaIds();
            var links = LinkLinksOf();
            yield return AgainZ();
            yield return Tap(p, ModFlyButton.TurnRight);
            yield return AgainClick();
            yield return Tap(p, ModFlyButton.Delete);
            yield return Wait(1.5f);
            Check("link 5: Z, R, the middle button and Delete do nothing",
                BuildMode.HeldBy(p) == null && RunaIds().SetEquals(before) && LinkAre(links) && LinkOn(p), LinkSays(p));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Check("link 5: Back ends link mode, not Build Mode, with nothing picked up",
                Flying(p) && !LinkOn(p) && BuildMode.HeldBy(p) == null, LinkSays(p));
        }

        private IEnumerator LinkPictures(ModPlayer p)
        {
            var button = _linkAt["ln-button"];
            yield return RundCamera(p, button + new Vector3(0f, 3f, 5.2f), button, "link, from 6 m");
            Check("link 6: pointing at the button outlines it and its three", RundOutlined(p) == 4, LinkSays(p));
            yield return Shot("rund-link-point");
            yield return LinkRow(p, LinkText.Things(3));
            Check("link 6: the lines' things stay outlined under the window", RundOutlined(p) == 4, LinkSays(p));
            yield return Shot("rund-link-window");
            KitProbe.Window(p)?.Close();
            yield return Wait(1f);
            yield return LinkLook(p, "ln-lamp");
            Check("link 6: pointing at the lamp outlines it and the button", RundOutlined(p) == 2, LinkSays(p));
            yield return RundCamera(p, button + new Vector3(0f, 30f, 12f), button, "link, from high up");
            yield return Shot("rund-link-high");
            float speed = DayNightCycle.InstanceExists ? DayNightCycle.Instance.GetSpeed() : 1f;
            yield return SetHour(LampNight);
            yield return RundCamera(p, button + new Vector3(0f, 3f, 5.2f), button, "link, at night");
            yield return Shot("rund-link-night");
            yield return SetHour(LampDay);
            if (DayNightCycle.InstanceExists) DayNightCycle.Instance.SetSpeed(speed);
        }

        private IEnumerator LinkHeld(ModPlayer p)
        {
            var door = _linkAt["ln-c"];
            var spot = OnGround(_field + new Vector3(20f, 0f, -32f));
            yield return RundCamera(p, spot + new Vector3(0f, 4f, 5f), spot, "link, a new button");
            var ready = new Outcome();
            yield return RundHold(p, HotButton, ready);
            if (!ready.Ok) yield break;
            yield return Wait(1f);
            Check("link 7: a new button 4 m from a free door is outlined with it", RundOutlined(p) == 2, LinkSays(p));
            yield return Shot("rund-link-held");
            var before = RunaIds();
            yield return LinkUse(p);
            yield return Wait(1f);
            var made = RunaIds().Where(i => !before.Contains(i)).ToList();
            var links = made.Count == 1 ? Overlay.Links(made[0]) : null;
            Check("link 7: put down, it's linked with that door", links != null && links.SequenceEqual(new[] { "ln-c" }),
                $"{made.Count} new, links {(links == null ? "none" : string.Join(" ", links))}");
            if (made.Count != 1) yield break;
            if (BuildMode.HeldBy(p) != null) yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            var o = RundLive(made[0]);
            yield return LookAt(p, Box(o.GameObject).center);
            yield return LinkUse(p);
            var held = BuildMode.HeldBy(p);
            var link = BuildMode.SessionOf(p).Link;
            Check("link 7: picked up again, outlined with its door, the line's end on the thing in the hand",
                held != null && RundOutlined(p) == 2 && link.Ends.Count == 1 && link.Own?.Thing == held, LinkSays(p));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            yield return Tap(p, ModFlyButton.Undo);
            yield return Wait(2f);
            Check("link 7: undo takes the new button away", RunaIds().SetEquals(before), $"{RunaIds().Count} records for {before.Count}");
        }

        private IEnumerator LinkFar(ModPlayer p)
        {
            var character = LocalPc().GetPlayerTransform().position;
            var from = character + new Vector3(0f, 20f, 70f);
            yield return RundCamera(p, from, _linkAt["ln-button"], "link, 70 m off");
            using (var log = new LogCapture(true))
            {
                Linking.Start(p, "ln-button");
                yield return Wait(3f);
                var link = BuildMode.SessionOf(p).Link;
                Info($"[rund] link 8: ln-a {(RundLive("ln-a") == null ? "is streamed out" : "stayed in")}");
                Check("link 8: far off, link mode is on with a line to each place and no error",
                    LinkOn(p) && link.Ends.Count == 3 && !log.Lines.Any(l => l.Contains("Building ended after an error")),
                    $"{link.Ends.Count} ends, {LinkSays(p)}");
                yield return Shot("rund-link-far");
            }
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
        }

        // With a pad. The window's A is the probe's press on its row: fed flight buttons don't reach a window.
        private IEnumerator LinkSecond(ModPlayer p)
        {
            var joined = new Outcome();
            yield return JoinSecond(joined);
            if (!joined.Ok) { Check("link 9: tried (they join)", false, "not tried"); yield break; }
            var two = Player(1);
            yield return Wait(4f);
            Check("link 9: only the first door linked to start", Overlay.SetLinks("ln-button", new[] { "ln-a" }, p));
            var button = _linkAt["ln-button"];
            yield return StandUp(LocalPcs()[1], OnGround(_field + new Vector3(3f, 0f, -6f)), button);
            var flying = new Outcome();
            yield return Begin(two, flying);
            if (!flying.Ok) yield break;
            KitProbe.ForcePad(true);
            yield return LinkLook(two, "ln-button");
            yield return Tap(two, ModFlyButton.Extra1);
            yield return Wait(1f);
            KitProbe.Press(two, LinkText.Row);
            yield return Wait(1f);
            yield return LinkLook(two, "ln-b");
            yield return LinkUse(two);
            Check("link 9: the second player links with a pad", LinkAre("ln-a", "ln-b"), LinkSays(two));
            Linking.Start(p, "ln-button");
            yield return LinkLook(p, "ln-lamp");
            yield return LinkUse(p);
            Check("link 9: both players' links are there", LinkAre("ln-a", "ln-b", "ln-lamp"), LinkSays(p));
            yield return RundCamera(p, button + new Vector3(3f, 6f, 8f), button + new Vector3(0f, 0f, -5f), "link, the first half");
            yield return RundCamera(two, button + new Vector3(-3f, 6f, 8f), button + new Vector3(0f, 0f, -5f), "link, the second half");
            yield return Shot("rund-link-two");
            yield return Tap(two, ModFlyButton.Back);
            yield return Wait(1f);
            Check("link 9: B ends the second player's link mode only", !LinkOn(two) && Flying(two) && LinkOn(p), LinkSays(two));
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);
            Again.Keep(p, new Again.Thing { Key = "wall" });
            Again.Keep(two, new Again.Thing { Key = "wall" });
            yield return AgainZ();
            yield return Wait(1f);
            Check("link 9: Z is the keyboard player's only", BuildMode.HeldBy(p) != null && BuildMode.HeldBy(two) == null,
                $"first {Named(BuildMode.HeldBy(p))}, second {Named(BuildMode.HeldBy(two))}");
            yield return Tap(two, ModFlyButton.TurnLeft);
            yield return Wait(1f);
            Check("link 9: LB is the second player's own", BuildMode.HeldBy(two) != null, Named(BuildMode.HeldBy(two)));
            yield return Tap(p, ModFlyButton.Back);
            yield return Tap(two, ModFlyButton.Back);
            yield return Wait(1f);
            KitProbe.ForcePad(null);
            BuildMode.CameraOf(two)?.Stop();
        }

        private IEnumerator LinkFrames(List<float> into)
        {
            into.Clear();
            yield return Frames(30);
            for (int i = 0; i < 300; i++)
            {
                yield return Frames(1);
                into.Add(Time.unscaledDeltaTime * 1000f);
            }
            into.Sort();
        }

        private IEnumerator LinkCost(ModPlayer p)
        {
            var button = _linkAt["ln-button"];
            // 10.8 m off: pointing works to 12 m.
            yield return RundCamera(p, button + new Vector3(0f, 6f, 9f), button, "link, cost");
            var s = BuildMode.SessionOf(p);
            var thing = Overlay.LinkThing("ln-button");
            Check("link 10: three lines again", Overlay.SetLinks("ln-button", new[] { "ln-a", "ln-b", "ln-lamp" }, p));
            yield return Wait(1f);
            var clock = Stopwatch.StartNew();
            for (int i = 0; i < 200; i++) Linking.Show(s, thing, "ln-button", null, null);
            double lines = clock.Elapsed.TotalMilliseconds / 200;
            clock.Restart();
            for (int i = 0; i < 200; i++) Linking.Show(s, null, null, null, null);
            double nothing = clock.Elapsed.TotalMilliseconds / 200;
            Check("link 10: at most 0.1 ms a frame with three lines, 0.005 with nothing pointed at", lines <= 0.1 && nothing <= 0.005,
                $"{lines:F4} ms and {nothing:F5} ms");

            // Eight doors outlined against one.
            var records = new StringBuilder();
            var doors = new List<string>();
            for (int i = 0; i < 7; i++)
            {
                doors.Add("ln-more-" + i);
                records.Append(i == 0 ? "" : ",").Append(RunaLine(doors[i], LinkDoor, doors[i], OnGround(_field + new Vector3(-15f + i * 5f, 0f, -30f))));
            }
            _store.Flush();
            Check("link 10: seven more doors are planted", UseFile(WithRecords(FileText(), records)));
            var stand = new Outcome();
            yield return RunaWait(() => doors.All(d => RundLive(d) != null), 30f, "seven more doors", stand);
            Check("link 10: the seven doors stand", stand.Ok, $"{doors.Count(d => RundLive(d) != null)} of {doors.Count}");
            if (!stand.Ok) yield break;
            yield return LookAt(p, button);
            var one = new List<float>();
            var eight = new List<float>();
            var again = new List<float>();
            Check("link 10: one door linked", Overlay.SetLinks("ln-button", new[] { "ln-a" }, p));
            yield return LinkFrames(one);
            int outlinedOne = RundOutlined(p);
            Check("link 10: with one door two things are outlined", outlinedOne == 2, $"{outlinedOne}");
            Check("link 10: eight doors linked", Overlay.SetLinks("ln-button", doors.Concat(new[] { "ln-a" }).ToList(), p));
            yield return LinkFrames(eight);
            int outlined = RundOutlined(p);
            Check("link 10: with eight doors nine things are outlined", outlined == 9, $"{outlined}");
            yield return Shot("rund-link-eight");
            Check("link 10: one door linked again", Overlay.SetLinks("ln-button", new[] { "ln-a" }, p));
            yield return LinkFrames(again);
            int outlinedAgain = RundOutlined(p);
            Check("link 10: with one door again two things are outlined", outlinedAgain == 2, $"{outlinedAgain}");
            string says = $"median {one[150]:F2} ms with one, {eight[150]:F2} with eight (outlined {outlinedOne}, {outlined}, {outlinedAgain}), {again[150]:F2} with one again";
            // Two readings of the same that differ say the PC isn't quiet.
            if (Mathf.Abs(one[150] - again[150]) > 1f) Info("[rund] link 10: PC not quiet, not judged: " + says);
            else Check("link 10: eight outlines cost at most 1 ms a frame", eight[150] - one[150] <= 1f, says);
        }
    }
}
