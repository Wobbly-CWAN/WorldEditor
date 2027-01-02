// Run A: one launch per edition, Only = runa, nothing else runs. A world made new for the run
// (CatNewWorld), achievements blocked, the mark checked before every spawn (RunaGate), saved values compared after
// every section. Each section sets up what it needs itself: none depends on another having run.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using HarmonyLib;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static SelfTest _runaSelf;   // set once the gate is in
        private bool _runaArmed;
        private readonly Dictionary<string, string> _runaPlaced = new Dictionary<string, string>();   // record id → key
        private const BindingFlags RunaStatic = BindingFlags.NonPublic | BindingFlags.Static;

        // ------------------------------------------------------------------ the gate

        /// <summary>The mod spawns by itself as records stream in, so every spawn and respawn of the toolkit is checked.
        /// Throws when it can't be patched: then no world loads.</summary>
        private void RunaGate()
        {
            var type = typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature", true);
            var harmony = new Harmony(RunaGateId);
            foreach (var name in new[] { "Spawn", "Respawn" })
            {
                var method = AccessTools.Method(type, name) ?? throw new MissingMethodException("WorldObjectsFeature", name);
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(SelfTest), nameof(RunaMaySpawn)));
                var info = Harmony.GetPatchInfo(method);
                if (info == null || !info.Prefixes.Any(p => p.owner == harmony.Id)) throw new InvalidOperationException(name + " couldn't be gated");
            }
            if (AccessTools.Method(type, "ReportFailedLater") == null) throw new MissingMethodException("WorldObjectsFeature", "ReportFailedLater");
            // Standing things: the request, and the moment a working one becomes the game's own object (at a put-down).
            foreach (var (name, prefix) in new[] { ("SpawnStanding", nameof(RunaMaySpawn)), ("MakeReal", nameof(RunaMayMakeReal)) })
            {
                var method = AccessTools.Method(type, name) ?? throw new MissingMethodException("WorldObjectsFeature", name);
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(SelfTest), prefix));
                var info = Harmony.GetPatchInfo(method);
                if (info == null || !info.Prefixes.Any(p => p.owner == harmony.Id)) throw new InvalidOperationException(name + " couldn't be gated");
            }
            _runaSelf = this;
            CatSay("spawn, respawn and standing things are gated");
        }

        private const string RunaGateId = "cwan.buildmodeselftest.spawngate";

        /// <summary>Null when every way of spawning still has the gate's prefix, else why not. Never throws.</summary>
        private static string RunaGateMissing()
        {
            try
            {
                if (_runaSelf == null) return "the spawn gate isn't installed";
                var type = typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature", true);
                foreach (var name in new[] { "Spawn", "Respawn", "SpawnStanding", "MakeReal" })
                {
                    var info = Harmony.GetPatchInfo(AccessTools.Method(type, name));
                    if (info == null || !info.Prefixes.Any(p => p.owner == RunaGateId)) return name + " isn't gated";
                }
                return null;
            }
            catch (Exception e) { return "the spawn gate can't be checked: " + e.Message; }
        }

        /// <summary>The second lock, before a Run list does anything at all: the loaded world is the one this run made,
        /// achievements are blocked, the gate is in. False (and a FAIL): the list ends there.</summary>
        private bool RunLocked(string list)
        {
            var why = CatNotOurs() ?? RunaGateMissing();
            if (why != null) Check($"{list}: a world this run made, and the spawn gate", false, why);
            return why == null;
        }

        private static bool RunaMaySpawn(Action<ModRespawnResult, ModWorldObject> done)
        {
            string no;
            try { no = _runaSelf.RunaRefusal(); }
            catch (Exception e) { no = "the check threw: " + e.Message; }
            if (no == null) return true;
            try { CatSay("spawn REFUSED: " + no); } catch { }
            // As the toolkit refuses: the answer comes later, not inside the caller.
            AccessTools.Method(typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldObjectsFeature", true), "ReportFailedLater")
                .Invoke(null, new object[] { done });
            return false;
        }

        private static bool RunaMayMakeReal(ref bool __result)
        {
            string no;
            try { no = _runaSelf.RunaRefusal(); }
            catch (Exception e) { no = "the check threw: " + e.Message; }
            if (no == null) return true;
            try { CatSay("standing thing REFUSED: " + no); } catch { }
            __result = false;
            return false;
        }

        private string RunaRefusal()
        {
            if (!_runaArmed) return "the run isn't armed";
            if (_catStop != null) return _catStop;
            var notOurs = CatNotOurs();
            if (notOurs != null)
            {
                if (!_roundRuns) _catStop = notOurs;   // the round changes worlds: refused now, asked again the next time
                return notOurs;
            }
            if (!Achievements.OffInThisWorld)   // after a reload the toolkit reads the world's mark within a second
            {
                typeof(ModWorldObjects).Assembly.GetType("ModdingToolkit.WorldFeature", true).GetMethod("LoadNow", RunaStatic).Invoke(null, null);
                // The round's filled save (M09, M13) is this run's own copy, without the toolkit's mark.
                if (_roundRuns && !Achievements.OffInThisWorld) Achievements.SwitchOffInThisWorld(this, "the shared round");
                if (!Achievements.OffInThisWorld) return "achievements aren't off in this world";
            }
            return null;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Every new piece in the world: no listed script and no asset id.</summary>
        private void RunaClean(string how)
        {
            var wrong = new List<string>();
            int looked = 0;
            foreach (var o in NewOnes().Where(o => !o.IsPlain))
            {
                looked++;
                var go = o.GameObject;
                wrong.AddRange(_catRemoveTypes.Where(t => ModInterop.Components(go, t, true).Count > 0).Select(t => $"{Overlay.NameOf(o)}: {t.Name}"));
                if (go.GetComponentsInChildren<HawkNetworkBehaviour>(true).Any(b => !RundNoRealId(b))) wrong.Add(Overlay.NameOf(o) + ": an asset id");
            }
            Check($"runa clean: nothing {how} has a listed script or an asset id", wrong.Count == 0, $"{looked} looked at; {string.Join(", ", wrong.ToArray())}");
        }

        private string RunaLines(IEnumerable<string> ids)
        {
            _store.Flush();
            return string.Join("\n", ids.Select(RunaRecord).ToArray());
        }

        private static void RunaValue(string name, object value, string limit) => Info($"[runa] {name} = {value} (limit {limit})");

        private static IEnumerator RunaWait(Func<bool> cond, float seconds, string what, Outcome result = null)
        {
            var got = result ?? new Outcome();
            yield return Until(cond, seconds, got);
            if (!got.Ok) Info($"[runa] waited {seconds:F0} s for {what}: it didn't happen");
        }

        /// <summary>One section: the clock time, its own limit, nothing left open or pretended, the values compared.</summary>
        private IEnumerator RunaSection(int n, string name, IEnumerator e, float limit)
        {
            Info($"[runa] section {n} '{name}' starts {DateTime.Now:HH:mm:ss}");
            bool noPace = Icons.NoPace, noAgain = BuildMode.NoAgain, noMenu = BuildMode.NoMenuAtStart;
            try { yield return Guard($"runa {n}: {name}", e, limit); }
            finally
            {
                Hook("PretendGuest").SetValue(null, false);
                Icons.NoPace = noPace;
                BuildMode.NoAgain = noAgain;
                BuildMode.NoMenuAtStart = noMenu;
                foreach (var p in Net.LocalPlayers.ToList())
                {
                    BuildMode.CameraOf(p)?.Stop();
                    KitProbe.Window(p)?.Close();
                    ModMenu.Close(p);
                }
                _probeCamera?.Stop();
                _probeCamera = null;
            }
            yield return DropJoinedPlayers();
            yield return Wait(0.5f);
            if (_runaArmed) CatUnchanged($"section {n}");
        }

        private IEnumerator RunA()
        {
            if (!Auto.Value) { Info("[runa] only in the automatic run: nothing done"); yield break; }
            _catStop = null;
            if (!RunLocked("runa")) yield break;
            BuildMode.NoMenuAtStart = true;   // the helpers expect to fly with nothing open; sections 3 and 9 check the menu
            yield return RunaSection(0, "start", RunaStart(true), 240f);
            if (_store == null || !_runaArmed || _catStop != null) { Check("runa: the start reached a world of this run and its store", false, _catStop ?? "no store, or not armed"); yield break; }
            yield return RunaSection(1, "spawnprepare", RunaToolkit("SpawnPrepareChecks"), 90f);
            yield return RunaSection(2, "unsafe", RunaUnsafe(), 240f);
            yield return RunaSection(2, "temple vase", RunaVase(), 180f);
            yield return RunaSection(3, "menu", RunaMenu(), 300f);
            yield return RunaSection(4, "icons", RunaIcons(), 780f);
            yield return RunaSection(5, "placing", RunaPlacing(), 600f);
            yield return RunaSection(6, "for slice 4", RunaForSlice4(), 240f);
            yield return RunaSection(7, "World 5's file", RunaWorld5(), 180f);
            yield return RunaSection(8, "away and back", RunaAway(), 300f);
            yield return RunaSection(9, "icongrid and split screen", RunaSplit(), 420f);
            Info($"[runa] sections done {DateTime.Now:HH:mm:ss}: {(_catStop == null ? "no saved value changed" : "STOPPED: " + _catStop)}");
            Check("runa: no achievement was tried", _runaTried.Count == 0, string.Join(", ", _runaTried.ToArray()));
            Check("runa: player 1's saved values never changed, and spawning was possible", _runaArmed && _catStop == null, _catStop ?? "");
        }

        // ------------------------------------------------------------------ 0 and 1

        private IEnumerator RunaStart(bool newIcons)
        {
            var back = new Outcome();
            yield return WaitCharacter(LocalPc(), back, 60f);
            if (!back.Ok) { Check("runa: a character to work with", false); yield break; }
            yield return Wait(5f);   // as after a reload (CatReload): the missions have been read by then
            _runaArmed = CatArm();
            Check("runa: a new world of this run, achievements off, the values readable", _runaArmed, _catStop ?? "");
            ComputeMask();
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            _file = StorePath();
            // So the icons are made in this run, not read from an earlier one's.
            string icons = Icons.StoreFolder;
            if (newIcons && Directory.Exists(icons)) Directory.Move(icons, $"{icons}-before-runa-{DateTime.Now:yyyyMMdd-HHmmss}");
            yield return RunaWait(() => Overlay.CanEdit, 30f, "Overlay.CanEdit");
            Check("runa: the host can edit", Overlay.CanEdit, Overlay.WhyNot ?? "");
        }

        private IEnumerator RunaToolkit(string method)
        {
            var test = PluginInstance("cwan.toolkitselftest");
            var section = test?.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
            Check($"ToolkitSelfTest has {method}", section != null);
            if (section != null) yield return (IEnumerator)section.Invoke(test, null);
        }

        /// <summary>On the open ground, flying over it; <see cref="_field"/> is where the builder stands.</summary>
        private IEnumerator RunaField(Outcome result)
        {
            result.Ok = false;
            BuildMode.CameraOf(Player(0))?.Stop();
            var reached = new Outcome();
            yield return Travel(Far.x, Far.y, () => Ground(Far.x, Far.y), reached);
            if (!reached.Ok) { Check("runa: the open ground is reached", false, reached.Detail); yield break; }
            _field = OnGround(LocalPc().GetPlayerTransform().position - Vector3.up * HipsUp);
            yield return OverField(_field, result);
        }

        private static string RunaLine(string id, string key, string name, Vector3 at) =>
            "{\"id\":\"" + id + "\",\"kind\":\"prop\",\"key\":\"" + key + "\",\"name\":\"" + name + "\",\"pos\":["
            + Numbers(at.x, at.y, at.z) + "],\"rot\":[0,0,0,1],\"physics\":false}";

        private static IEnumerable<CatalogueItem> RunaItems() => Catalogue.All.SelectMany(p => p.Items).Where(i => Catalogue.Offered(i.Key));

        private static CatalogueItem RunaSafe(string word) =>
            RunaItems().First(i => i.Kind == 'L' && !i.Unsafe && i.Name.IndexOf(word, StringComparison.OrdinalIgnoreCase) >= 0 && ModWorldObjects.IsKnown(i.Key));

        // ------------------------------------------------------------------ 2. unsafe records and a guest

        private IEnumerator RunaUnsafe()
        {
            if (!_runaArmed || _catStop != null) { Check("runa unsafe: spawning is allowed", false, _catStop ?? "not armed"); yield break; }
            var unsafes = new[] { CatPick("money"), CatPick("museum"), CatPick("coin") };
            var chair = RunaSafe("chair");
            var guids = new List<(Guid guid, int known)>[3];
            for (int i = 0; i < 3; i++)
            {
                guids[i] = new List<(Guid, int)>();
                var load = new CatLoad();
                yield return CatKnownGuids(unsafes[i].Id, guids[i], load);
                load.Release();
            }
            var middle = OnGround(new Vector3(Far.x, 30f, Far.y + 8f));
            var records = new StringBuilder();
            for (int i = 0; i < 3; i++) records.Append(RunaLine("st-unsafe-" + i, unsafes[i].Id, unsafes[i].Name, middle + new Vector3((i - 1) * 2f, 0.3f, 0f))).Append(',');
            records.Append(RunaLine("st-chair", chair.Key, chair.Name, middle + new Vector3(4f, 0.1f, 0f)));
            Check("runa unsafe: the four records are written", UseFile(WithRecords(CleanText(), records)));
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            Func<bool> all = () => unsafes.All(u => NewOf(u.Id) != null) && NewOf(chair.Key) != null;
            var came = new Outcome();
            yield return RunaWait(all, 30f, "the money, the museum piece, the coin and the chair", came);
            Check("runa unsafe: all four come near the player", came.Ok, NewState());
            yield return Wait(1f);
            for (int i = 0; i < 3; i++)
            {
                var o = NewOf(unsafes[i].Id);
                if (o == null) continue;
                var go = o.GameObject;
                var scripts = _catRemoveTypes.Where(t => ModInterop.Components(go, t, true).Count > 0).Select(t => t.Name).ToArray();
                var kept = go.GetComponentsInChildren<GUIDComponent>(true).Count(c => guids[i].Any(g => g.guid == c.GetGUID().ToGuid()));
                Check($"runa unsafe: {unsafes[i].Name} has no listed script and no GUID of the prefab", scripts.Length == 0 && kept == 0,
                    $"scripts [{string.Join(", ", scripts)}], {kept} prefab GUIDs");
            }
            CatUnchanged("the unsafe records came");
            yield return Shot("runa-unsafe");

            var p = Player(0);
            yield return Tap(p, MenuKeys.Open);
            yield return RunaWait(() => KitProbe.Window(p)?.Title == BuildMenu.Title, 5f, "the Build menu");
            bool wasOpen = KitProbe.Window(p)?.Title == BuildMenu.Title;
            string linesBefore = RunaLines(new[] { "st-unsafe-0", "st-unsafe-1", "st-unsafe-2", "st-chair" });
            ModWorldObject inHand = null;
            Overlay.Take(unsafes[0].Id, middle + new Vector3(-7f, 1f, 0f), Quaternion.identity, (r, o) => inHand = o);
            yield return RunaWait(() => inHand != null, 22f, "a money bag to hold");
            bool holding = inHand != null && inHand.IsHeld;   // Take hands it over already held
            // Asked for in the same moment as the guest comes.
            ModWorldObject late = null;
            bool answered = false;
            Overlay.Take(unsafes[0].Id, middle + new Vector3(-5f, 1f, 0f), Quaternion.identity, (r, o) => { late = o; answered = true; });
            Hook("PretendGuest").SetValue(null, true);
            float t0 = Time.realtimeSinceStartup;
            var gone = new Outcome();
            yield return RunaWait(() => (inHand == null || !inHand.IsValid) && unsafes.All(u => NewOf(u.Id) == null), 5f, "the unsafe three to go", gone);
            RunaValue("unsafe gone after s", (Time.realtimeSinceStartup - t0).ToString("F2"), "1");
            Check("runa unsafe: with a guest the three are gone within 1 s and the chair stays", gone.Ok && gone.Seconds <= 1f && NewOf(chair.Key) != null, NewState());
            Check("runa unsafe: a held unsafe one is gone too", holding && !inHand.IsValid, $"held {holding}");
            yield return Wait(0.5f);
            Check("runa unsafe: the Build menu was open and the guest closed it", wasOpen && KitProbe.Window(p)?.Title != BuildMenu.Title, $"was open {wasOpen}");
            yield return RunaWait(() => answered, 25f, "the answer to the one asked for");
            yield return Wait(2f);
            Check("runa unsafe: one asked for as the guest came never appears", answered && late == null && NewOf(unsafes[0].Id) == null, $"answered {answered}, {NewState()}");
            Hook("PretendGuest").SetValue(null, false);
            var again = new Outcome();
            yield return RunaWait(all, 5f, "the three to come back", again);
            Check("runa unsafe: without the guest all three are back within 5 s", again.Ok, NewState());
            Check("runa unsafe: the records are the same as before the guest", RunaLines(new[] { "st-unsafe-0", "st-unsafe-1", "st-unsafe-2", "st-chair" }) == linesBefore);
            RunaClean("brought in from the file");

            // ---- the real way: taken in build mode, so it's in the hand as a player has it ----
            yield return RunaCarriedBag(p, unsafes[0].Id);
            foreach (var c in NewRecords()) Overlay.Delete(c);
            yield return Wait(2f);
        }

        /// <summary>A money bag carried in Build mode; a guest takes it out of the hand.</summary>
        private IEnumerator RunaCarriedBag(ModPlayer p, string bag)
        {
            KitProbe.Window(p)?.Close();
            yield return Wait(0.5f);
            // The pretend guest of an earlier part ends Build mode, as it should.
            if (!Flying(p)) { var at = new Outcome(); yield return Begin(p, at); if (!at.Ok) yield break; }
            BuildMode.Take(p, bag);
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 22f, "a money bag carried in build mode");
            var carried = BuildMode.HeldBy(p);
            Check("runa unsafe: build mode carries a money bag without a guest", carried != null, $"flying {Flying(p)}");
            if (carried != null)
            {
                Hook("PretendGuest").SetValue(null, true);
                var dropped = new Outcome();
                yield return RunaWait(() => BuildMode.HeldBy(p) == null, 5f, "the carried one to go", dropped);
                yield return Wait(0.5f);
                Check("runa unsafe: with a guest the carried one is gone within 1 s and Build mode ends",
                    dropped.Ok && dropped.Seconds <= 1f && !carried.IsValid && !Flying(p),
                    $"gone {dropped.Ok} after {dropped.Seconds:F2} s, valid {carried.IsValid}, flying {Flying(p)}");
                Hook("PretendGuest").SetValue(null, false);
            }
        }

        // ------------------------------------------------------------------ 2. the vase that can hold a museum piece

        private const string RunaVaseId = "8798c2ed5a383f34bab3ef56ef8a79e4";   // Temple Vase

        private IEnumerator RunaVase()
        {
            if (!_runaArmed || _catStop != null) { Check("runa vase: spawning is allowed", false, _catStop ?? "not armed"); yield break; }
            var spot = OnGround(new Vector3(Far.x - 12f, 30f, Far.y + 8f));
            UseFile(WithRecords(CleanText(), new StringBuilder(RunaLine("st-vase", RunaVaseId, "Temple Vase", spot + Vector3.up * 0.2f))));
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            yield return RunaWait(() => NewOf(RunaVaseId) != null, 30f, "the vase from the file");
            var fromFile = NewOf(RunaVaseId);
            var p = Player(0);
            BuildMode.NoAgain = true;
            yield return RunaPick(p, Catalogue.Find(RunaVaseId));
            var fromMenu = BuildMode.HeldBy(p);
            if (fromMenu != null) yield return PutNew(p, OnGround(_field + new Vector3(0f, 0f, 4f)));
            Check("runa vase: one from the file and one from the menu are there", fromFile != null && fromMenu != null && BuildMode.HeldBy(p) == null, NewState());
            var type = typeof(DynamicObject).Assembly.GetType("DestructableDynamicObject");
            foreach (var (vase, how) in new[] { (fromFile, "from the file"), (fromMenu, "from the menu") })
            {
                if (vase == null || !vase.IsValid) continue;
                var inside = ModInterop.Components(vase.GameObject, type, true).ToList();
                var chances = inside.Select(c => Convert.ToSingle(CatGet(c, "spawnObjectPercentage"))).ToList();
                Check($"runa vase: the one {how} has no chance of anything inside", inside.Count > 0 && chances.All(c => c == 0f),
                    $"{inside.Count} part(s), [{string.Join(", ", chances.Select(c => c.ToString()).ToArray())}]");
            }
            var whole = fromFile != null && fromFile.IsValid ? fromFile : fromMenu;   // whichever one is there
            var broken = whole != null && whole.IsValid ? ModInterop.Components(whole.GameObject, type, true).FirstOrDefault() : null;
            if (broken == null) { Check("runa vase: one can be broken", false); yield break; }
            var before = new HashSet<int>(UnityEngine.Object.FindObjectsOfType<DynamicObject>().Select(d => d.gameObject.GetInstanceID()));
            AccessTools.Method(type, "Break").Invoke(broken, new object[] { null });
            yield return Wait(3f);
            var museum = typeof(DynamicObject).Assembly.GetType("MuseumArtifact");
            var came = UnityEngine.Object.FindObjectsOfType<DynamicObject>().Where(d => !before.Contains(d.gameObject.GetInstanceID())).ToList();
            var pieces = came.Where(d => ModInterop.Components(d.gameObject, museum, true).Count > 0).Select(d => d.gameObject.name).ToArray();
            Check("runa vase: breaking one brings no museum piece", pieces.Length == 0, $"{came.Count} new object(s); [{string.Join(", ", pieces)}]");
            yield return Shot("runa-vase");
            foreach (var c in NewRecords()) Overlay.Delete(c);
            yield return Wait(2f);
        }

        // ------------------------------------------------------------------ 3. the menu

        private IEnumerator RunaSearch(ModPlayer p, string words)
        {
            BuildMenu.SearchIn(p, words);
            yield return Wait(3f);
        }

        private IEnumerator RunaMenu()
        {
            var at = new Outcome();
            yield return RunaField(at);
            if (!at.Ok) yield break;
            var p = Player(0);
            BuildMode.CameraOf(p)?.Stop();
            yield return Wait(1f);
            BuildMode.NoMenuAtStart = false;
            ModMenu.Open(p);
            yield return Wait(0.8f);
            bool pressed = KitProbe.OpenEntry(p, "Build mode");
            yield return RunaWait(() => Flying(p) && KitProbe.Window(p)?.Title == BuildMenu.Title, 8f, "flying with the Build menu open");
            Check("runa menu: 'Build mode' in the Tab menu starts flying and opens the menu",
                pressed && Flying(p) && KitProbe.Window(p)?.Title == BuildMenu.Title, $"pressed {pressed}, flying {Flying(p)}, window '{KitProbe.Window(p)?.Title}'");
            if (KitProbe.Window(p)?.Title != BuildMenu.Title) yield break;
            foreach (var tab in new[] { Catalogue.Recent, Catalogue.Everything }.Concat(Catalogue.Categories()))
            {
                if (KitProbe.Window(p) == null) break;
                KitProbe.Window(p).TabId = tab;
                yield return Wait(5f);
                Info($"[runa] tab {tab}: shown '{KitProbe.Window(p)?.TabId}', {KitProbe.List(p)?.Items ?? 0} cells");
                if (KitProbe.Window(p)?.TabId == tab) yield return Shot("runa-tab-" + tab);
            }
            yield return RunaSearch(p, "couch");
            int found = KitProbe.List(p)?.Items ?? 0;
            yield return Shot("runa-search-couch");
            yield return RunaSearch(p, "zzz");
            int none = KitProbe.List(p)?.Items ?? 0;
            yield return Shot("runa-search-zzz");
            Check("runa menu: 'couch' finds cells and 'zzz' none", found > 0 && none == 0, $"{found} and {none}");
            yield return RunaSearch(p, "");

            var couch = RundByKey(RundCornerSofa);
            if (couch == null) { Check("runa menu: the Build menu has the corner sofa", false); yield break; }
            KitProbe.Window(p).TabId = couch.Tab;
            yield return Wait(1f);
            bool picked = KitProbe.Press(p, couch.Name);
            yield return Wait(0.5f);
            Check("runa menu: a pick closes it", picked && KitProbe.Window(p)?.Title != BuildMenu.Title, $"pressed {picked}");
            yield return RunaWait(() => BuildMode.HeldBy(p) != null, 25f, couch.Name + " to arrive");
            yield return Wait(1f);
            yield return Tap(p, ModFlyButton.Back);
            yield return Wait(1f);

            var watch = System.Diagnostics.Stopwatch.StartNew();
            BuildMenu.Open(p);
            yield return null;
            double ms = watch.Elapsed.TotalMilliseconds;
            RunaValue("menu second opening ms", ms.ToString("F0"), "150");
            Check("runa menu: it opens in under 150 ms the second time", KitProbe.Window(p)?.Title == BuildMenu.Title && ms < 150.0, $"{ms:F0} ms");
            KitProbe.Window(p).TabId = "recent";
            yield return Wait(2f);
            Check("runa menu: Recent has the pick", KitProbe.Rows(p).Any(r => r.Label == couch.Name), $"{KitProbe.List(p)?.Items ?? 0} cells");
            yield return Shot("runa-recent");
        }
    }
}
