// Run B2, Only = runb2: what Run B didn't prove, after its fixes.
// Only = "runb2 full" (Game Pass) adds what that edition has never shown of slice 5. The safety is Run B's (RunB.cs).
// Every section starts from a cleared place and clears up after itself, also when it fails.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private const string B2FromLoopSpider = "11d68a2f43444324899a4ea1544cb980";
        private const string SbCaterpillar = "fec8d475006b2f146946204af8893ca7";

        // The rest of the 18 standing things with scripts that require each other (plan section 2): 11 beds, Wind Turbine,
        // Crazy Golf Hole 6, Seesaw, Roller Coaster Carts. Double Bed Blue, Windmill and Caterpillar are in sections 4 and 5.
        private static readonly string[] B2Pairs =
        {
            "0bc8134ec5bfb9d4c8291f4fd3d87583", "15163dd0674ff8849b77db6b3d11e2e2", "70945b696eb0a1848a75fe1904937899",
            "a9b29a9ea519b4b44ae3b57e101e31ef", "175a3842901226743a0f7762cd9120c4", "3be7c6c7bbc510a49bd03f07b5b5aaf9",
            "4a06d57fd4869ae48ab21f6d4e435a97", "cd54d394c223a4c429cf49eabe572634", "37fd9e9e60b193c4d867d26166cf2e75",
            "4381f40acd9ff0144888c393bf79e499", "8fe88ae5750c7844fb4785610e1625d4", "945bff2b7cb7d544ba06f1368b463307",
            "a31d4cbf8f5479145a4f813c2b334e7f", "93be67ab520df324aa039975563241ab", "76d5cb2ef26e25343b51eb68dc00919b",
        };

        /// <summary>What the loop of 2026-12-24 couldn't settle: refused or bad there, or its pivot is far from what it shows.</summary>
        private static readonly string[] B2FromLoop =
        {
            "11d68a2f43444324899a4ea1544cb980", "8e997eb4b426e57459f9ab4cb63f0a04", "84a17a7ba8244b540bc75a99794a121e",
            "f2980e61e6f80814c941653b85171c12", "aed46442fbf38ec4b8cdbac5574ab0dc", "7c80a4f63dcf3e545bd1e52617f8f14f",
            "4863603cd067bb44dae409a9a1c66b27", "4c613c2ef5b5f25498b19f0a0d69503e", "704fdda186601db44af810028375a3b0",
            "7d4aafca45a43504fa15b20c98ccd317", "e07cd4f54c16bd04ea5bfc6d7f5b46e5", "1b079926db61fb14d9409031a750bebc",
            "c226cd69aef1dc5459d983ea983dfa64", "45740e9df1d822346a7410154237d709", "a704a84d7b9337448a099e6b0b2be280",
            "37b5f3f010002a846b2a4cd370bf427c", "0346465c1f0836d4eab2d4f97d0ca92f", "453a71bab2fe47a47b355312235cca2a",
            "b614cd7ee84944f4e88cf9041f406cc0", "ffc3ea362d132724ba78539bb4d8d7ee", "ebbd6ac84ffab81458c0f1e80eef4ef6",
            "4a7fa3d20e418464da10bea6aee95ea2", "e921a09c2479fc34b8af3062fd40e673", "69941348c7829c04ba3947997c289387",
            "90c7a0fbe7f8ec048854091a699f6098", "e905c487bb9d092458db45edc2e754b2", "fa62e47f225c795449fdb00dcc5e3aa3",
            "a58f6c0d0c434ef4e8fc905119be4d6e", "c70f1b88bbee9a9408ed4b4d1c5feb31", "0f88707af8dff314d946c71d398801a1",
            "5bbdde36ad477b743bbf0d78af7f76a6", "9c001b198568cfa4c8019ec36b742b51", "f7c10eb9f3e98b848ab46a94fdc228b0",
            "aa37b0c2a5387134785f0f0e6aea8241", "2729b0215d186c0499d4957d794c679f", "c678a54575c798d4fa96b55932ac4b37",
            "e4155f25bd07d194daa7a47b9600cfe5", "e24e0d6118fcbc5479f7cfa339b3e562", "17dbb54870fa4ef4a959c010718aea69",
            "88c8bd3b64b7766468485b0793ea7d35", "8b1b87debb7c2514589d3c2f0ef69f69", "415439b8b275a3d4a8c42d2646a94bda",
            "68edb9c758a9a3d41a8aedd27b8b301c", "58ed15b44041e994cac20038347e9d38", "078fd647ca531c4449df188022402d79",
            // Refused on Game Pass only: Jelly Car Machine, Lab PC, Sewer Tunnel 5, 5-1, 5-2, 5-4, 5-6, and Jungle
            // Roundabout (an extinguisher stood there).
            "03e94b4dc4ec69f41a1a749b2dbfe7bf", "4187cdb115aaf1648b2dfc03338e15eb", "8155d36b5370d1a44959c5c93c2fa1d1",
            "c20963fb7de3ab244a258e1cc1357379", "c15671831edbc664b87560c39b7b644d", "c33fefc66754f9540a079ccc36aa7299",
            "661d5565456b25045a0ca87f8e64154c", "fed3846c27c86a64fa100962a71f0b57",
        };

        private const string B2FishAtUnload = "COLLECT_ALL_FISH_ON_WOBBLY_ISLAND";

        private float _b2Speed = 1f;   // the day's speed as the world came

        private IEnumerator RunB2(bool full)
        {
            if (!Auto.Value) { Info("[runb2] only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            if (!RunLocked("runb2")) yield break;
            BuildMode.NoMenuAtStart = true;
            _runaPlaced.Clear();
            yield return RunaTimed(1, "start", RunaStart(false), 240f);
            // Also before the first clearing: in a world that isn't this run's own nothing is written or deleted.
            if (_store == null || !_runaArmed || _catStop != null)
            {
                Check("runb2: the start reached a world of this run and its store", false, _catStop ?? "no store, or not armed");
                yield break;
            }
            if (DayNightCycle.InstanceExists) _b2Speed = DayNightCycle.Instance.GetSpeed();
            using (var log = new LogCapture(true))
            {
                yield return B2Section(2, "colours: B brings it back", B2Back(), 150f);
                yield return B2Section(2, "colours: delete under the eyedropper", RunbNotDrawn("a delete"), 150f);
                yield return B2Section(2, "colours: two players' wheels", RunbTwo(), 180f);
                yield return B2Section(2, "colours: the change list", B2ChangeList(), 120f);
                yield return B2Section(2, "colours: the money bag", B2Bag(), 120f);
                yield return B2Section(3, "colour window", B2Window(), 300f);
                if (full)
                {
                    yield return B2Section(3, "toolkit: colour", RunaToolkit("ColourChecks"), 240f);
                    _runbWheelSeconds = 15f;
                    yield return B2Section(3, "colours", RunbColours(), 420f);
                    _runbWheelSeconds = 60f;
                    yield return B2Section(3, "in the hand", RunbHand(), 360f);
                    yield return B2Section(3, "same ones", RunbSameOnes(), 300f);
                    yield return B2Section(3, "eyedropper", RunbDropper(), 420f);
                    yield return B2Section(3, "4 players' pictures", RunbSplit(4), 600f);
                    yield return B2Section(3, "away and reload", RunbAway(), 360f);
                }
                yield return B2Section(4, "one of each", SbOneOfEach(new[] { SbLamp, SbBed, SbWindmill, SbGolf, SbLift, SbPresent, SbCaterpillar, SbFence }, false), 600f);
                yield return B2Section(5, "the windmill in the hand", SbBigInHand(SbWindmill), 180f);
                yield return B2Section(5, "the windmill on a slope", B2OnField(SbSlope()), 180f);
                yield return B2Section(5, "where player 2 stands", B2OnField(SbWhereAnother()), 180f);
                yield return B2Section(6, "the other pairs, one by one", B2OneByOne(log, "pairs", B2Pairs), 420f);
                yield return B2Section(6, "a working thing with nothing solid", B2NoSolid(), 120f);
                yield return B2Section(6, "what the loop refused, one by one", B2OneByOne(log, "loop", B2FromLoop), 820f);
                yield return B2Section(6, "a street sign from both sides", B2Sign(), 150f);
                yield return B2Section(6, "Trial Room 2 Bridge", B2Bridge(), 150f);
                yield return B2Section(7, "away and back", SbAwayOne(true), 360f);
                yield return B2Section(8, "a pet in a deleted bed", SbPetInBed(), 150f);
                yield return B2Section(9, "200 at night, and a guest", B2Night(), 480f);

                Info("[runb2] section 10: end checks");
                var aside = log.Lines.Where(l => l.Contains("setting it aside") || l.Contains("set aside as")).ToList();
                Check("runb2: no file of the loaded world was set aside", aside.Count == 0, string.Join(" | ", aside.Take(3).ToArray()));
                var errors = log.Lines.Where(l => l.Contains("Exception") && (l.Contains("BuildModeMod.") || l.Contains("MapOverlay."))
                    && !l.Contains(SbOnPurpose) && !l.Contains(RunbGuest)).ToList();
                foreach (var line in errors.Take(10)) Info("[runb2] " + (line.Length > 400 ? line.Substring(0, 400) : line));
                Check("runb2: no exception from our code", errors.Count == 0, $"{errors.Count} lines");
            }
            Info($"[runb2] sections done {DateTime.Now:HH:mm:ss}: {(_catStop == null ? "no saved value changed" : "STOPPED: " + _catStop)}");
            // The game tries this one itself whenever a world unloads, so the reload in the full list does too.
            var tried = _runaTried.Where(a => a != B2FishAtUnload).ToList();
            Check("runb2: no achievement was tried", tried.Count == 0, string.Join(", ", tried.ToArray()));
            Check("runb2: player 1's saved values never changed, and spawning was possible", _runaArmed && _catStop == null, _catStop ?? "");
        }

        private IEnumerator B2Section(int n, string name, IEnumerator e, float limit)
        {
            yield return Guard($"runb2 clear before {name}", B2Clear(), 90f);
            yield return RunaTimed(n, name, e, limit);
            yield return Guard($"runb2 records after {name}", B2Recorded(name), 10f);
            yield return Guard($"runb2 clear after {name}", B2Clear(), 90f);
        }

        /// <summary>Before the clearing hides it: nothing of ours stands without a record, and no record has two.</summary>
        private IEnumerator B2Recorded(string name)
        {
            yield return Wait(1.5f);   // the once-a-second look takes away what has lost its record
            var recordFor = typeof(Overlay).GetMethod("RecordFor", RunaStatic);
            if (recordFor == null) { Check("runb2: Overlay.RecordFor is there", false); yield break; }
            var pieces = NewOnes().Where(o => o.IsValid && !o.IsHeld && !o.IsPlain).ToList();
            var records = pieces.Select(o => (recordFor.Invoke(null, new object[] { o }) as MapItem)?.Id).ToList();
            var wrong = pieces.Where((o, i) => records[i] == null || records.IndexOf(records[i]) != i).ToList();
            Check($"runb2 {name}: each thing of ours has a record of its own", wrong.Count == 0,
                $"{wrong.Count} of {pieces.Count}: {string.Join(", ", wrong.Take(6).Select(Named).ToArray())}");
        }

        /// <summary>Nothing held, open, pretended or joined, the day as it was, and nothing of ours in the world.</summary>
        private IEnumerator B2Clear()
        {
            Hook("PretendGuest").SetValue(null, false);
            _probeCamera?.Stop();
            _probeCamera = null;
            foreach (var p in Net.LocalPlayers.ToList())
            {
                KitProbe.Window(p)?.Close();
                ModMenu.Close(p);
                if (BuildMode.HeldBy(p) != null && Flying(p)) yield return Tap(p, ModFlyButton.Back);
                BuildMode.CameraOf(p)?.Stop();
            }
            yield return DropJoinedPlayers();
            if (DayNightCycle.InstanceExists)
            {
                DayNightCycle.Instance.SetTimeOfDay(90f);
                DayNightCycle.Instance.SetSpeed(_b2Speed);
            }
            yield return RunbEmpty();
        }

        /// <summary>A part that expects the builder over the open ground.</summary>
        private IEnumerator B2OnField(IEnumerator part)
        {
            var at = new Outcome();
            yield return RunbField(at);
            if (at.Ok) yield return part;
        }

        // ------------------------------------------------------------------ 2. colours, the rest

        private IEnumerator B2Back()
        {
            if (!RunbReady("b2 back")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            yield return RunbPut(RunbSofa(), _field + new Vector3(-3f, 0f, 6f), got);
            yield return RunbPut(RunbLamp(), _field + new Vector3(3f, 0f, 6f), got);
            foreach (var (piece, name) in new[] { (got[0], "couch"), (got[1], "lamp") })
            {
                if (piece == null || !piece.IsValid) { Check($"runb2 back: the {name} is there", false, "it's missing"); continue; }
                yield return LookAt(p, Box(piece.GameObject).center);
                yield return RunbWindow(p, piece, at);
                if (!at.Ok) continue;
                yield return RunbSwatch(p, RunbRed, true);
                string kept = RunbDrawn(piece);
                yield return RunbSwatch(p, RunbYellow, false);
                string hovered = RunbDrawn(piece);
                KitProbe.Back(p);
                yield return Frames(8);
                // "?" or nothing after the mesh: its renderer shows no colours of ours, and comparing that proves nothing.
                Check($"runb2 back: the {name} shows the kept colour", !kept.EndsWith("?") && !kept.EndsWith(":"), kept);
                Check($"runb2 back: B closes and the {name} is as it was kept", !ColourWindow.IsOpen(p) && hovered != kept && RunbDrawn(piece) == kept,
                    $"open {ColourWindow.IsOpen(p)}, kept {kept}, on the swatch {hovered}, now {RunbDrawn(piece)}");
            }
        }

        private IEnumerator B2ChangeList()
        {
            if (!RunbReady("b2 list")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var got = new List<ModWorldObject>();
            yield return RunbPut(RunbSofa(), _field + new Vector3(0f, 0f, 6f), got);
            if (got[0] == null || !Overlay.SetColour(got[0], 1, RunbRed)) Check("runb2 list: a couch in a colour of its own", false);
            else yield return RunbList(Player(0), "runb2-ui-list");
        }

        private IEnumerator B2Bag()
        {
            if (!RunbReady("b2 bag")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            yield return RunaCarriedBag(Player(0), CatPick("money").Id);
        }

        // ------------------------------------------------------------------ 3. the colour window

        private static readonly string[] B2Tiles = { ColourWindow.OriginalLabel, ColourWindow.MoreLabel, ColourWindow.PickLabel };

        private static string B2Tile(ModPlayer p) => KitProbe.Rows(p).FirstOrDefault(r => r.Focused && r.Kind == "tile")?.Label;

        private static IEnumerator B2Key(KeyCode key)
        {
            KitProbe.FeedKeys("", key);
            yield return Frames(3);
        }

        private void B2InView(ModPlayer p, string what)
        {
            var outside = B2Tiles.Concat(new[] { ColourWindow.SameLabel }).Where(l => !KitProbe.InView(p, l)).ToList();
            Check($"runb2 window, {what}: the three tiles and '{ColourWindow.SameLabel}' are in view", outside.Count == 0,
                "not: " + string.Join(", ", outside.ToArray()));
        }

        /// <summary>Eight swatches pressed, so "Last used" is full.</summary>
        private IEnumerator B2Fill(ModPlayer p, ModWorldObject o, Outcome result)
        {
            yield return LookAt(p, Box(o.GameObject).center);
            yield return RunbWindow(p, o, result);
            if (!result.Ok) yield break;
            for (int i = 0; i < 8; i++)
            {
                KitProbe.Swatch(p, "all", i, true);
                yield return Frames(4);
            }
            KitProbe.Window(p)?.Close();
            yield return Frames(5);
        }

        private IEnumerator B2Window()
        {
            if (!RunbReady("b2 window")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var chairs = new List<ModWorldObject>();
            yield return RunbPut(RunbChair(), _field + new Vector3(-3f, 0f, 6f), chairs);
            var sofas = new List<ModWorldObject>();
            foreach (var spot in new[] { new Vector3(3f, 0f, 6f), new Vector3(-6f, 0f, 10f), new Vector3(0f, 0f, 10f), new Vector3(6f, 0f, 10f) })
                yield return RunbPut(RunbSofa(), _field + spot, sofas);
            var chair = chairs[0];
            if (chair == null || sofas.Any(o => o == null)) { Check("runb2 window: a chair and four couches", false); yield break; }

            yield return B2Fill(p, sofas[0], at);
            if (!at.Ok) yield break;
            foreach (var (piece, parts) in new[] { (chair, 1), (sofas[0], 2) })
            {
                yield return LookAt(p, Box(piece.GameObject).center);
                yield return RunbWindow(p, piece, at);
                if (!at.Ok) continue;
                Check($"runb2 window: {Overlay.NameOf(piece)} has {parts} part(s)", Overlay.ColourParts(piece) == parts, $"{Overlay.ColourParts(piece)}");
                B2InView(p, $"{parts} part(s)");
                yield return Shot($"runb2-colour-{parts}part");
                Check($"runb2 window, {parts} part(s): 'Last used' has 8", KitProbe.Swatch(p, "last", 7, false));
                if (parts == 2)
                {
                    // Swatches 8, 24 and 40 end the lines beside the tiles.
                    // The cursor walks there: KitProbe.Swatch is the mouse and doesn't move it.
                    foreach (var (index, tile) in new[] { (7, ColourWindow.OriginalLabel), (23, ColourWindow.MoreLabel), (39, ColourWindow.PickLabel) })
                    {
                        KitProbe.Focus(p, "all");
                        yield return Frames(3);
                        for (int i = 0; i < index / 8; i++) yield return B2Key(KeyCode.DownArrow);
                        for (int i = 0; i < 7; i++) yield return B2Key(KeyCode.RightArrow);
                        KitProbe.FeedKeys("", KeyCode.RightArrow);
                        yield return Frames(5);
                        string right = B2Tile(p);
                        KitProbe.FeedKeys("", KeyCode.LeftArrow);
                        yield return Frames(5);
                        Check($"runb2 window: right from swatch {index + 1} is '{tile}', and left goes back", right == tile && B2Tile(p) == null,
                            $"right '{right ?? "no tile"}', left '{B2Tile(p) ?? "no tile"}'");
                    }
                    KitProbe.Focus(p, ColourWindow.OriginalLabel);
                    yield return Frames(3);
                    KitProbe.FeedKeys("", KeyCode.DownArrow);
                    yield return Frames(5);
                    Check("runb2 window: down from the first tile is the second", B2Tile(p) == ColourWindow.MoreLabel, B2Tile(p) ?? "no tile");
                    yield return RunbMoreColours(p);
                    KitProbe.FeedPad(p, "B");
                    yield return Frames(8);
                    Check("runb2 window: B on the wheel comes back to 'More colours'", ColourWindow.IsOpen(p) && KitProbe.WheelColor(p) == null && B2Tile(p) == ColourWindow.MoreLabel,
                        $"open {ColourWindow.IsOpen(p)}, {B2Tile(p) ?? "no tile"}");
                    KitProbe.FeedPad(p, "B");
                    yield return Frames(8);
                    Check("runb2 window: and B there closes it", !ColourWindow.IsOpen(p));
                }
                KitProbe.Window(p)?.Close();
                yield return Frames(5);
            }

            var players = new List<ModPlayer>();
            yield return RunbPlayers(4, _field, players);
            if (players.Count < 4) yield break;
            for (int i = 0; i < 4; i++) yield return B2Fill(players[i], sofas[i], at);
            for (int i = 0; i < 4; i++)
            {
                yield return LookAt(players[i], Box(sofas[i].GameObject).center);
                yield return RunbWindow(players[i], sofas[i], at);
                if (at.Ok) B2InView(players[i], $"player {i + 1} of 4");
            }
            yield return Wait(0.5f);
            yield return Shot("runb2-colour-4p");
            foreach (var x in players) KitProbe.Window(x)?.Close();
            yield return Frames(8);
        }

        // ------------------------------------------------------------------ 6. the other pairs

        /// <summary>With the loop's own step (RunBLoop.cs): made, checked, pictured and deleted.</summary>
        private IEnumerator B2OneByOne(LogCapture log, string name, string[] keys)
        {
            if (!RunbReady("b2 " + name)) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            BuildMode.CameraOf(Player(0))?.Stop();
            var run = new LoopRun { Log = log };
            int mark = log.Count;
            yield return Wait(10f);
            foreach (var line in log.Since(mark).Where(l => l.Contains("Exception"))) run.Baseline.Add(LoopSignature(line));
            foreach (var key in keys)
            {
                if (_catStop != null) break;
                var item = SbItem(key);
                if (item == null) continue;
                yield return LoopOne(run, new List<CatalogueItem> { item }, new Outcome());
            }
            var bad = run.Results.Where(r => r.Status != "ok").ToList();
            Check($"runb2 {name}: all {keys.Length} are made, stand and go", run.Results.Count == keys.Length && bad.Count == 0,
                $"{run.Results.Count} tried; {string.Join("; ", bad.Select(r => $"{r.Item.Name} {r.Status} {r.Detail}").ToArray())}");
            Check($"runb2 {name}: no saved value changed", run.Changes.Count == 0 && _catStop == null, _catStop ?? string.Join("; ", run.Changes.ToArray()));
        }

        /// <summary>Haunted Tunnel Spider has no solid collider once it stands: pointed at by what it shows.</summary>
        private IEnumerator B2NoSolid()
        {
            if (!RunbReady("b2 no solid")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            var got = new List<ModWorldObject>();
            yield return RunbPut(SbItem(B2FromLoopSpider), _field + new Vector3(0f, 0f, 8f), got);
            var spider = got.FirstOrDefault();
            if (spider == null) { Check("runb2 no solid: the spider stands", false, "it's missing"); yield break; }
            yield return OverField(_field, at);
            if (!at.Ok) yield break;

            yield return B2LookAtShown(p, spider);
            var seen = ModWorldObjects.At(BuildMode.CameraOf(p).Aim, Aim.Range);
            bool solid = spider.GameObject.GetComponentsInChildren<Collider>().Any(c => c.enabled && !c.isTrigger);
            int outlined = Outlined();
            yield return Shot("runb2-no-solid");
            yield return Tap(p, ModFlyButton.Use);
            bool held = BuildMode.HeldBy(p) == spider && spider.IsHeld;
            Check("runb2 no solid: it's pointed at, outlined and picked up", !solid && seen == spider && outlined == 1 && held,
                $"solid {solid}, pointed at {Named(seen)}, outlined {outlined}, held {Named(BuildMode.HeldBy(p))}");
            if (!held) yield break;

            yield return PutNew(p, OnGround(_field + new Vector3(3f, 0f, 8f)));
            bool down = BuildMode.HeldBy(p) == null && spider.IsValid && !spider.IsHeld;
            Check("runb2 no solid: it's put down", down, $"held {Named(BuildMode.HeldBy(p))}");
            if (!down) yield break;

            yield return B2LookAtShown(p, spider);
            yield return Tap(p, ModFlyButton.Extra1);
            yield return Wait(1f);
            bool pressed = KitProbe.Press(p, "Delete");
            yield return Wait(1f);
            Check("runb2 no solid: its Change window deletes it", pressed && !spider.IsValid, $"pressed {pressed}, still there {spider.IsValid}");
        }

        private static IEnumerator B2LookAtShown(ModPlayer p, ModWorldObject o)
        {
            yield return LookAt(p, B2ShownBox(o.GameObject).center);
            yield return Wait(0.5f);
        }

        // In the loop's pictures the street signs were blank boards and the bridge wasn't seen: pictures and what they're
        // made of, to be judged by eye. No check of their own.

        private IEnumerator B2Sign()
        {
            var got = new List<ModWorldObject>();
            yield return B2ToLookAt("300824e7003b0844f830342d52a798b5", 8f, got);
            var sign = got.FirstOrDefault();
            if (sign == null) yield break;
            var go = sign.GameObject;
            var parts = go.GetComponentsInChildren<TMPro.TMP_Text>(true).Select(t => $"TMP '{t.name}' on {t.isActiveAndEnabled} '{t.text}'")
                .Concat(go.GetComponentsInChildren<UnityEngine.UI.Text>(true).Select(t => $"Text '{t.name}' on {t.isActiveAndEnabled} '{t.text}'"))
                .Concat(go.GetComponentsInChildren<UnityEngine.UI.Image>(true).Select(i => $"Image '{i.name}' on {i.isActiveAndEnabled} sprite '{(i.sprite != null ? i.sprite.name : "-")}'"))
                .Concat(go.GetComponentsInChildren<SpriteRenderer>(true).Select(r => $"SpriteRenderer '{r.name}' on {r.enabled && r.gameObject.activeInHierarchy} sprite '{(r.sprite != null ? r.sprite.name : "-")}'"))
                .Concat(go.GetComponentsInChildren<Canvas>(true).Select(c => $"Canvas '{c.name}' on {c.isActiveAndEnabled}"))
                .ToArray();
            Info($"[runb2] street sign, text and sprites: {(parts.Length == 0 ? "none" : string.Join("; ", parts))}");
            var box = B2ShownBox(go);
            // The board's face looks along the thinner side; it stands unturned.
            var face = box.size.x < box.size.z ? Vector3.right : Vector3.forward;
            float away = Mathf.Max(2.5f, box.extents.magnitude * 1.3f);
            yield return B2Picture(box.center + face * away, box.center, "runb2-sign-front");
            yield return B2Picture(box.center - face * away, box.center, "runb2-sign-back");
        }

        private IEnumerator B2Bridge()
        {
            const string bridge = "56faa9f2d3cbcfa4a9d9497d0ae28647";
            var item = Catalogue.Find(bridge);
            var got = new List<ModWorldObject>();
            float ahead = Mathf.Min(90f, 10f + (item?.Size ?? 0f) / 2f);
            yield return B2ToLookAt(bridge, ahead, got);
            var piece = got.FirstOrDefault();
            if (piece == null) yield break;
            var put = OnGround(_field + new Vector3(0f, 0f, ahead));
            var renderers = piece.GameObject.GetComponentsInChildren<Renderer>(true).Select(r =>
                $"'{r.name}' on {r.enabled && r.gameObject.activeInHierarchy} at {r.bounds.center:F1} size {r.bounds.size:F1}, {Vector3.Distance(r.bounds.center, put):F1} m off").ToArray();
            Info($"[runb2] bridge put at {put:F1}, {renderers.Length} renderers: {string.Join("; ", renderers)}");
            var at = B2ShownBox(piece.GameObject).center;
            float away = Mathf.Clamp(B2ShownBox(piece.GameObject).extents.magnitude * 1.3f, 8f, 60f);
            yield return B2Picture(at + new Vector3(0f, 0.5f, -0.8f) * away, at, "runb2-bridge");
        }

        /// <summary>Puts a standing thing ahead on the open ground and starts building there, to fly round it.</summary>
        private IEnumerator B2ToLookAt(string key, float ahead, List<ModWorldObject> got)
        {
            if (!RunbReady("b2 look")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            if (!at.Ok) yield break;
            yield return RunbPut(SbItem(key), _field + new Vector3(0f, 0f, ahead), got);
            if (got.FirstOrDefault() == null) yield break;
            yield return OverField(_field, at);
            if (!at.Ok) got.Clear();
        }

        private IEnumerator B2Picture(Vector3 from, Vector3 to, string name)
        {
            var p = Player(0);
            yield return FlyTo(p, from, 15f);
            yield return LookAt(p, to);
            yield return Wait(0.5f);
            yield return Shot(name);
        }

        private static Bounds B2ShownBox(GameObject go)
        {
            var shown = go.GetComponentsInChildren<Renderer>().Where(r => r.enabled && !(r is ParticleSystemRenderer)).ToList();
            var box = shown.Count > 0 ? shown[0].bounds : new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in shown) box.Encapsulate(r.bounds);
            return box;
        }

        // ------------------------------------------------------------------ 9. many at night, and a guest

        /// <summary>
        /// 30 lamp posts, 40 lit looks-only things and 130 others in one view at night. Their cost in 8 rounds of three states:
        /// all on, only the lights off, all hidden. Numbers, never a FAIL.
        /// </summary>
        private IEnumerator B2Night()
        {
            if (!RunbReady("b2 night")) yield break;
            var at = new Outcome();
            yield return RunbField(at);
            var lamp = SbItem(SbLamp);
            var lit = SbLitIds.Select(SbItem).Where(i => i != null).ToList();
            if (!at.Ok || lamp == null || lit.Count == 0) yield break;
            var others = Catalogue.All.SelectMany(x => x.Items)
                .Where(i => i.Kind == 'S' && i.Size > 0.5f && i.Size <= 4f && i.Key != SbLamp && !SbLitIds.Contains(i.Key)
                    && Catalogue.MayBeMade(i.Key) && ModWorldObjects.IsKnown(i.Key))
                .OrderBy(i => i.Key, StringComparer.Ordinal).Where((i, n) => n % 2 == 0).Take(130).ToList();
            var records = new StringBuilder();
            for (int n = 0; n < 200; n++)
            {
                var item = n < 30 ? lamp : n < 70 ? lit[(n - 30) % lit.Count] : others[(n - 70) % others.Count];
                // Every third place in turn, so the lit ones aren't all in the front rows.
                int place = n * 3 % 200;
                var spot = OnGround(_field + new Vector3((place % 20 - 9.5f) * 5f, 0f, 8f + place / 20 * 5f));
                records.Append(RunaLine("st-many-" + n, item.Key, item.Name, spot + Vector3.up * 0.05f)).Append(n < 199 ? "," : "");
            }
            int vsync = QualitySettings.vSyncCount, cap = Application.targetFrameRate;
            var renderers = new List<Renderer>();
            var lights = new List<Light>();
            try
            {
                yield return SetHour(270f);
                var p = Player(0);
                var view = _field + new Vector3(0f, 22f, -18f);
                var middle = _field + new Vector3(0f, 0f, 30f);
                yield return FlyTo(p, view, 15f);
                yield return LookAt(p, middle);
                yield return SbFrame("without the 200");
                Check("runb2 night: 200 records are written", UseFile(WithRecords(CleanText(), records)));
                yield return RunaWait(() => NewOnes().Count >= 200, 90f, "200 standing things to come");
                yield return Wait(2f);   // a double may come later
                Check("runb2 night: all 200 come", NewOnes().Count == 200,
                    $"{NewOnes().Count}; {string.Join(", ", NewRecords().Where(r => r.Status.ToString() != "Applied").Take(5).Select(r => r.Name + " " + r.Status).ToArray())}");
                yield return SbFrame("with the 200");
                yield return Shot("runb2-many-night");

                var made = NewOnes().Select(o => o.GameObject).ToList();
                renderers = made.SelectMany(g => g.GetComponentsInChildren<Renderer>()).Where(r => r.enabled).ToList();
                lights = made.SelectMany(g => g.GetComponentsInChildren<Light>()).Where(l => l.enabled).ToList();
                RunaValue("lights among the 200", lights.Count, "reported");
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                // 0: all on. 1: only the lights off. 2: all hidden.
                var orders = new[] { new[] { 0, 1, 2 }, new[] { 1, 2, 0 }, new[] { 2, 0, 1 }, new[] { 0, 2, 1 }, new[] { 2, 1, 0 }, new[] { 1, 0, 2 } };
                var on = new List<float>();
                var forLights = new List<float>();
                var forAll = new List<float>();
                for (int round = 0; round < 8; round++)
                {
                    var medians = new float[3];
                    foreach (int state in orders[round % orders.Length])
                    {
                        foreach (var r in renderers) if (r != null) r.enabled = state != 2;
                        foreach (var l in lights) if (l != null) l.enabled = state == 0;
                        var frames = new List<float>();
                        float t0 = Time.realtimeSinceStartup;
                        while (Time.realtimeSinceStartup - t0 < 2f)
                        {
                            yield return null;
                            if (Time.realtimeSinceStartup - t0 >= 0.5f) frames.Add(Time.unscaledDeltaTime * 1000f);
                        }
                        medians[state] = RunaMedian(frames);
                    }
                    on.Add(medians[0]);
                    forLights.Add(medians[0] - medians[1]);
                    forAll.Add(medians[0] - medians[2]);
                    Info($"[runb2] night round {round + 1}: all on {medians[0]:F1}, lights off {medians[1]:F1}, hidden {medians[2]:F1} ms");
                }
                foreach (var r in renderers) if (r != null) r.enabled = true;
                foreach (var l in lights) if (l != null) l.enabled = true;
                var noise = RunaSpread(on.Skip(1).Select((v, i) => v - on[i]).ToList());
                var lightCost = RunaSpread(forLights);
                var allCost = RunaSpread(forAll);
                RunaValue("night, frame noise, all on against all on, ms", $"median {noise.median:F2}, middle half {noise.low:F2} to {noise.high:F2}", "width 2");
                RunaValue("night, frame cost of the lights ms", $"median {lightCost.median:F2}, middle half {lightCost.low:F2} to {lightCost.high:F2}", "3 at most, else they go off beyond 60 m");
                RunaValue("night, frame cost of all 200 ms", $"median {allCost.median:F2}, middle half {allCost.low:F2} to {allCost.high:F2}", "reported");
                if (noise.high - noise.low > 2f) Info($"[runb2] night frame cost NOT MEASURABLE here: all on against all on spreads {noise.high - noise.low:F1} ms");

                var at2 = new Outcome();
                BuildMode.CameraOf(p)?.Stop();
                yield return GoHome(at2);
                if (!at2.Ok) Check("runb2 night: home is reached", false, at2.Detail);
                else
                {
                    Func<int> still = () => made.Count(g => g != null && g.activeInHierarchy);
                    var away = new Outcome();
                    yield return RunaWait(() => NewOnes().Count == 0 && still() == 0, 90f, "the 200 to go", away);
                    Check("runb2 night: 300 m away none of the 200 is left", away.Ok, $"{NewOnes().Count} listed, {still()} in the scene");
                }
                yield return RunaField(at);
                if (!at.Ok) yield break;
                yield return RunaWait(() => NewOnes().Count >= 200, 90f, "the 200 to come back");
                yield return Wait(2f);
                Check("runb2 night: back again, all 200 return", NewOnes().Count == 200, $"{NewOnes().Count}");

                p = Player(0);
                yield return FlyTo(p, view, 15f);
                yield return LookAt(p, middle);
                int count = NewOnes().Count, records0 = SbRecords();
                Hook("PretendGuest").SetValue(null, true);
                yield return Wait(3f);
                var near = NewOnes().FirstOrDefault(n => Vector3.Distance(n.GameObject.transform.position, _field) < 14f);
                if (near != null && Flying(p)) yield return SbPress(p, near, ModFlyButton.Use);
                Check("runb2 night: with a guest all stay, and nothing can be changed",
                    NewOnes().Count == count && SbRecords() == records0 && !Overlay.CanEdit && BuildMode.HeldBy(p) == null,
                    $"{count} then {NewOnes().Count}, can edit {Overlay.CanEdit}, held {Named(BuildMode.HeldBy(p))}");
                yield return Shot("runb2-many-guest");
                Hook("PretendGuest").SetValue(null, false);
            }
            finally
            {
                foreach (var r in renderers) if (r != null) r.enabled = true;
                foreach (var l in lights) if (l != null) l.enabled = true;
                QualitySettings.vSyncCount = vsync;
                Application.targetFrameRate = cap;
                Hook("PretendGuest").SetValue(null, false);
            }
        }
    }
}
