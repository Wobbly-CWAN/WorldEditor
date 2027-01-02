// The shared round's friend rows of Build Mode's test (S10 to S13, V01, V08, V11, V13 to V16). The
// driving test hands its friend in through RoundFriend (FriendRules.cs, IFriend); the rows run in the world it hosts,
// with everybody in Net.Players.
// A friend that doesn't answer, or answers nonsense, is a FAIL with that reason and ends the row.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using BuildModeMod;
using HawkNetworking;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using Round;
using UnityEngine;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        /// <summary>The driving test's friend, set by the driver.</summary>
        private object RoundFriend { get; set; }

        private IFriend Friend => RoundFriend == null ? null : _friend ?? (_friend = new FriendOver(RoundFriend, () => Time.realtimeSinceStartup));
        private IFriend _friend;

        // The island's runway, where the round's lawn maps stand when a V row needs them here.
        private static readonly Vector3 FrRunway = new Vector3(620f, 13.59f, -1182f);
        private static readonly Vector3 FrFromLawn = new Vector3(620f, -6.41f, -1202f);
        private static readonly Vector3 FrFar = new Vector3(415f, 25f, 250f);

        private static ModPlayer FrRemote => Net.Players.FirstOrDefault(p => !Net.LocalPlayers.Contains(p));

        private static bool FrWell(ModPlayer p) => p != null && p.IsDead != true && p.IsKnockedOut != true && p.Position != null;

        private static string FrHow(ModPlayer p) => p == null ? "not in the world"
            : $"at {p.Position}, dead {p.IsDead}, knocked out {p.IsKnockedOut}, seated {p.IsSeated}";

        // ---- asking

        private IEnumerator FrAsk(string id, string order, FriendReply reply, double seconds = 30)
        {
            if (Friend == null) { reply.Ok = false; reply.Why = "there is no friend in this run"; }
            else yield return Friend.Do(order, reply, seconds);
            if (!reply.Ok) RoundCheck(id, $"the friend answers '{order}'", false, reply.Why);
        }

        private sealed class FrThings
        {
            internal List<Seen> Friend, Host;
            internal bool Ok => Friend != null;
        }

        /// <summary>The same scan as the one behind the friend's mlist order: change both.</summary>
        private static List<Seen> RwScan(float x, float z, float r) =>
            UnityEngine.Object.FindObjectsOfType<PlayerVehicle>().Where(v => v).Select(v => v.gameObject)
                .Concat(UnityEngine.Object.FindObjectsOfType<WorldDynamicObject>().Where(w => w && !w.GetComponentInParent<PlayerVehicle>()).Select(w => w.gameObject))
                .Concat(UnityEngine.Object.FindObjectsOfType<HawkNetworkBehaviour>().Where(b => b && !b.GetComponentInParent<PlayerVehicle>()
                    && !b.GetComponentInParent<PlayerCharacter>() && !b.GetComponentInParent<PlayerController>()).Select(b => b.gameObject))
                .Distinct()
                .Where(g => new Vector2(g.transform.position.x - x, g.transform.position.z - z).magnitude <= r)
                .Select(g => new Seen
                {
                    Name = g.name.Replace("(Clone)", "").Replace(' ', '_'),
                    X = g.transform.position.x, Y = g.transform.position.y, Z = g.transform.position.z,
                    Drawn = g.GetComponentsInChildren<Renderer>(true).Any(d => d.enabled && d.gameObject.activeInHierarchy),
                }).ToList();

        private IEnumerator FrList(string id, Vector3 at, float r, FrThings things)
        {
            var reply = new FriendReply();
            yield return FrAsk(id, FormattableString.Invariant($"mlist:{at.x:F1}:{at.z:F1}:{r:F0}"), reply);
            things.Friend = things.Host = null;
            if (!reply.Ok) yield break;
            things.Friend = FriendRules.List(reply.Lines);
            things.Host = RwScan(at.x, at.z, r);
            if (things.Friend == null) RoundCheck(id, "the friend's list can be read", false, reply.Text);
        }

        /// <summary>The friend's list equals the host's; looked at again for a while, as things travel.</summary>
        private IEnumerator FrSame(string id, string text, Vector3 at, float r, FrThings things = null)
        {
            things = things ?? new FrThings();
            string differ = null;
            for (int i = 0; i < 4; i++)
            {
                yield return Wait(i == 0 ? 1f : 5f);
                yield return FrList(id, at, r, things);
                if (!things.Ok) yield break;
                differ = FriendRules.Differ(things.Host, things.Friend, 1.5f);
                if (differ == null) break;
            }
            RoundCheck(id, text, differ == null, differ ?? $"{things.Friend.Count(s => s.Drawn)} things");
        }

        /// <summary>The friend's PC has its player where the host has them, and something under them.</summary>
        private IEnumerator FrFeet(string id, string text, float? height = null)
        {
            var reply = new FriendReply();
            yield return FrAsk(id, "feet", reply);
            if (!reply.Ok) yield break;
            var feet = FriendRules.Feet(reply.Lines);
            var them = FrRemote;
            bool ok = feet is var f && f != null && FrWell(them) && f.Value.Floor != null && Mathf.Abs(f.Value.Y - f.Value.Floor.Value) < 2.5f
                && Vector3.Distance(new Vector3(f.Value.X, f.Value.Y, f.Value.Z), them.Position.Value) < 2.5f
                && (height == null || Mathf.Abs(f.Value.Y - height.Value) < 2.5f);
            RoundCheck(id, text, ok, $"friend's PC: {reply.Text}; host: {FrHow(them)}" + (height == null ? "" : $"; wanted height {height}"));
        }

        /// <summary>The friend is back in the world and answers, after a leave.</summary>
        private IEnumerator FrBack(string id, Outcome result)
        {
            var back = new Outcome();
            yield return Until(() => FrRemote?.Position != null && Friend?.Here == true, 200f, back);
            result.Ok = back.Ok;
            if (!back.Ok) RoundCheck(id, "the friend is back in the world", false, "not within 200 s");
            else yield return Wait(10f);
        }

        /// <summary>Sends the friend out for <paramref name="seconds"/> and waits until the host has seen them go.</summary>
        private IEnumerator FrLeave(string id, int seconds, Outcome result)
        {
            var reply = new FriendReply();
            yield return FrAsk(id, "leave:" + seconds, reply);
            result.Ok = reply.Ok;
            if (!reply.Ok) yield break;
            var gone = new Outcome();
            yield return Until(() => FrRemote == null, 60f, gone);
            result.Ok = gone.Ok;
            if (!gone.Ok) RoundCheck(id, "the friend leaves", false, "still there after 60 s");
        }

        // ---- getting about

        private IEnumerator FrPut(ModPlayer player, Vector3 feet)
        {
            if (player == null) yield break;
            bool done = false;
            player.Teleport(this, feet, null, true, r => done = true);
            yield return Until(() => done, 30f);
        }

        /// <summary>Everybody side by side, 2 m apart.</summary>
        private IEnumerator FrPutAll(Vector3 feet)
        {
            var players = Net.Players.ToList();
            for (int i = 0; i < players.Count; i++) yield return FrPut(players[i], feet + Vector3.right * (2f * i - 2f));
            yield return Wait(4f);
        }

        private IEnumerator FrWorld(string id, WorldKind wanted, Outcome result)
        {
            result.Ok = true;
            if (ModWorld.Kind == wanted) yield break;
            var trip = wanted == WorldKind.Empty ? (object)ModEmptyWorld.Go(this) : ModEmptyWorld.Leave(this);
            yield return Until(() => ModWorld.Kind == wanted && Net.Players.All(p => p.Position != null), 150f, result);
            if (!result.Ok) RoundCheck(id, "the trip to the " + wanted + " world", false, $"now {ModWorld.Kind} ({trip})");
            else yield return Wait(10f);
        }

        // ---- maps and games

        private string FrText(string id, string name)
        {
            using (var stream = typeof(SelfTest).Assembly.GetManifestResourceStream("BuildModeSelfTest.round." + name + ".wobblymap"))
            {
                if (stream == null) { RoundCheck(id, $"the map {name} is built into the test (-p:RoundData)", false); return null; }
                using (var reader = new StreamReader(stream)) return reader.ReadToEnd();
            }
        }

        private static MapFile FrRead(string id, string text)
        {
            if (text == null) return null;
            var map = MapFile.ReadMap(text, out var problem);
            if (map == null) RoundCheck(id, "the map is read", false, problem);
            return map;
        }

        /// <summary>A lawn map of the round, moved to the island's runway; also written as file:<paramref name="file"/>.</summary>
        private MapFile FrIsland(string id, string name, string file)
        {
            var text = FrText(id, name);
            if (text == null) return null;
            text = FriendRules.Moved(text, "island", FrFromLawn.x, FrFromLawn.y, FrFromLawn.z, file);
            if (Overlay.MapsFolder.Contains("maps-e")) File.WriteAllText(Path.Combine(Overlay.MapsFolder, file + ".wobblymap"), text);
            return FrRead(id, text);
        }

        /// <summary>The places of a map's things that are the game's own, which every list must have.</summary>
        private static List<float[]> FrPlaces(MapFile map) => map.Items.Where(i => i.Kind == "prop" || i.Kind == "vehicle")
            .Select(i => RundPoint(i.Pos)).Select(v => new[] { v.x, v.y, v.z }).ToList();

        private static bool FrStart(object owner, string mode, string map, out string why)
        {
            var type = RoundGame.Script("WobblyScript.ScriptModes");
            var start = type?.GetMethods().FirstOrDefault(m => m.Name == "Start" && m.GetParameters().Length == 4);
            if (start == null) { why = "WobblyScript isn't there"; return false; }
            var arguments = new object[] { owner, mode, map, null };
            bool ok = (bool)start.Invoke(null, arguments);
            why = arguments[3] as string;
            return ok;
        }

        /// <summary>Starts a mode and waits until its map stands.</summary>
        private IEnumerator FrGame(string id, string mode, string map, Outcome result)
        {
            result.Ok = FrStart(this, mode, map, out var why);
            if (result.Ok) yield return Until(() => RoundGame.Loaded != null, 60f, result);
            if (!result.Ok) RoundCheck(id, $"{mode} starts on {map}", false, why ?? "no map after 60 s");
            else yield return Wait(12f);
        }

        private IEnumerator FrStop(string id)
        {
            RoundGame.StopMode(this, "the row");
            RoundGame.Unload("the row");
            var gone = new Outcome();
            yield return Until(() => RoundGame.Running == null && RoundGame.Loaded == null, 30f, gone);
            if (!gone.Ok) RoundCheck(id, "the game and its map end", false, "still there after 30 s");
            yield return Wait(5f);
        }

        /// <summary>The pack "round" on, through the Map Editor test, which holds it.</summary>
        private IEnumerator FrPack(string id, Outcome result)
        {
            result.Ok = false;
            var other = PluginInstance("cwan.mapeditorselftest");
            var on = other?.GetType().GetMethod("RoundPackOn", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            if (on == null) { RoundCheck(id, "the Map Editor test is there to switch the pack \"round\" on", false); yield break; }
            var outcome = new Outcome();
            yield return (IEnumerator)on.Invoke(other, new object[] { id, outcome });
            result.Ok = outcome.Ok;
        }

        /// <summary>
        /// A part that another mod's test plays: IEnumerator <paramref name="name"/>(..., Outcome o) on their plugin.
        /// SKIP (not built) while they don't have it.
        /// </summary>
        private IEnumerator FrTheirs(string id, string name, params object[] arguments)
        {
            var other = PluginInstance("cwan.wobblyscript.selftest");
            var method = other?.GetType().GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public
                | System.Reflection.BindingFlags.NonPublic);
            if (method == null) { Skip(id, "not built: multiplayer's " + name); yield break; }
            var outcome = new Outcome();
            yield return (IEnumerator)method.Invoke(other, arguments.Concat(new object[] { outcome }).ToArray());
            RoundCheck(id, name + " passes", outcome.Ok, outcome.Detail);
        }

        private static readonly string[] FrMoments = { "a", "b", "c", "d", "e", "f" };
        private int _frMoment;

        /// <summary>V15: the friend's list at a moment of another row; another test's V02 calls it too.</summary>
        private IEnumerator RoundAt(string moment, Outcome o)
        {
            var at = Net.LocalPlayers.FirstOrDefault()?.Position;
            if (at == null) { RoundCheck("V15" + FrMoments[0], moment + ": the host's player is there", false); yield break; }
            yield return FrSame("V15" + FrMoments[_frMoment++ % FrMoments.Length], moment + ": the friend's list is the host's", at.Value, 60f);
        }

        // ------------------------------------------------------------------ S10 to S13: the friend with our mods, on the lawn

        private IEnumerator FrLawn(string id, Outcome result)
        {
            yield return FrWorld(id, WorldKind.Empty, result);
            if (!result.Ok) yield break;
            yield return FrPutAll(new Vector3(-30f, 21f, -30f));
        }

        private static readonly Vector3 FrLawnMid = new Vector3(0f, 20f, 40f);

        private IEnumerator Row_S10(Outcome o)
        {
            var ok = new Outcome();
            yield return FrLawn("S10", ok);
            if (!ok.Ok) yield break;
            yield return FrFeet("S10a", "the friend is on the lawn too");
            var map = FrRead("S10", FrText("S10", "n30"));
            if (map == null) yield break;
            Layer layer = null;
            yield return RwLoad("S10", map, "N30", l => layer = l, ok);
            if (!ok.Ok) yield break;
            try
            {
                var reply = new FriendReply();
                yield return FrAsk("S10b", "page:Maps", reply, 30);
                if (reply.Ok)
                {
                    RoundCheck("S10b", "the friend's F2 page names the map", reply.Lines.Any(l => l.IndexOf("N30", StringComparison.OrdinalIgnoreCase) >= 0), reply.Text);
                    RoundCheck("S10c", "and has no buttons", reply.Lines.Count > 0 && !reply.Lines.Any(l => l.StartsWith("row button ", StringComparison.Ordinal)
                        || l.StartsWith("row submenu ", StringComparison.Ordinal)), reply.Text);
                }
                yield return FrSame("S10d", "the friend has the map's things", FrLawnMid, 60f);
            }
            finally { Overlay.UnloadLayer(layer, "the row ends"); }
            yield return Wait(4f);
        }

        private IEnumerator Row_S11(Outcome o)
        {
            var ok = new Outcome();
            yield return FrLawn("S11", ok);
            if (!ok.Ok) yield break;
            var map = FrRead("S11", FrText("S11", "n100"));
            if (map == null) yield break;
            yield return FrLeave("S11", 20, ok);
            if (!ok.Ok) yield break;
            Layer layer = null;
            yield return RwLoad("S11", map, "N100", l => layer = l, ok);
            if (!ok.Ok) yield break;
            try
            {
                yield return FrBack("S11a", ok);
                if (!ok.Ok) yield break;
                var things = new FrThings();
                yield return FrSame("S11b", "a friend who joins while the map is loaded has the host's things", FrLawnMid, 60f, things);
                if (things.Ok) RoundCheck("S11c", "all of the map's", FriendRules.NotThere(FrPlaces(map), things.Friend, 2f) == 0,
                    $"{FriendRules.NotThere(FrPlaces(map), things.Friend, 2f)} of {FrPlaces(map).Count} places empty");
                yield return FrFeet("S11d", "and stands on the ground");
            }
            finally { Overlay.UnloadLayer(layer, "the row ends"); }
            yield return Wait(4f);
        }

        private IEnumerator Row_S12(Outcome o)
        {
            var ok = new Outcome();
            yield return FrLawn("S12", ok);
            if (!ok.Ok) yield break;
            float ground = Net.LocalPlayers.First().Position?.y ?? 21f;
            var map = FrRead("S12", FrText("S12", "tower60"));
            if (map == null) yield break;
            Layer layer = null;
            yield return RwLoad("S12", map, "Tower60", l => layer = l, ok);
            if (!ok.Ok) yield break;
            var them = FrRemote;
            try
            {
                yield return FrPutAll(new Vector3(0f, 81f, 27f));
                yield return FrFeet("S12a", "the friend stands on the tower", ground + 60f);
                var gone = new Outcome();
                yield return RwUnload(layer, gone);
                yield return Wait(3f);
                var all = Net.Players.ToList();
                RoundCheck("S12b", "everybody is on the lawn, alive, not knocked out",
                    all.All(p => FrWell(p) && Mathf.Abs(p.Position.Value.y - ground) < 2.5f), string.Join(" | ", all.Select(FrHow).ToArray()));
                them = FrRemote;
                RoundCheck("S12c", "the friend has a place of their own",
                    FrWell(them) && all.Where(p => p != them && FrWell(p)).All(p => Vector3.Distance(p.Position.Value, them.Position.Value) > 0.5f),
                    string.Join(" | ", all.Select(FrHow).ToArray()));
                yield return FrFeet("S12d", "the friend's PC has them on the lawn too", ground);
            }
            finally { Overlay.UnloadLayer(layer, "the row ends"); }
        }

        private IEnumerator Row_S13(Outcome o)
        {
            var ok = new Outcome();
            yield return FrLawn("S13", ok);
            if (!ok.Ok) yield break;
            var before = new FrThings();
            yield return FrList("S13", FrLawnMid, 60f, before);
            var map = FrRead("S13", FrText("S13", "n100"));
            if (map == null || !before.Ok) yield break;
            Layer layer = null;
            yield return RwLoad("S13", map, "N100", l => layer = l, ok);
            if (!ok.Ok) yield break;
            var gone = new Outcome();
            yield return RwUnload(layer, gone);
            var after = new FrThings();
            yield return FrSame("S13a", "after the unload the friend's list is the host's", FrLawnMid, 60f, after);
            if (!after.Ok) yield break;
            RoundCheck("S13b", "and as it was before the map", FriendRules.Differ(before.Friend, after.Friend, 1.5f) == null,
                FriendRules.Differ(before.Friend, after.Friend, 1.5f));
            yield return FrPack("S13", ok);
            if (!ok.Ok) yield break;
            yield return FrGame("S13c", "round:walk", "file:tower60", ok);
            if (!ok.Ok) yield break;
            yield return FrStop("S13");
            yield return FrGame("S13c", "round:walk", "file:start20", ok);
            if (!ok.Ok) yield break;
            yield return FrSame("S13c", "after a switch of game the friend's list is the host's", FrLawnMid, 60f);
            yield return FrStop("S13");
        }

        // ------------------------------------------------------------------ V01: a deleted bench

        private IEnumerator Row_V01(Outcome o)
        {
            var ok = new Outcome();
            yield return FrWorld("V01", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            var map = FrRead("V01", FrText("V01", "own_island"));
            if (map == null) yield break;
            var record = map.Items.FirstOrDefault(i => i.Name == "Bench 1");
            if (record == null) { RoundCheck("V01", "the map deletes a bench", false); yield break; }
            var bench = RundPoint(record.Pos ?? record.At);
            yield return FrPutAll(bench + new Vector3(0f, 1f, 4f));
            var things = new FrThings();
            yield return FrList("V01", bench, 2f, things);
            if (!things.Ok) yield break;
            var names = new HashSet<string>(things.Friend.Where(s => s.Drawn && s.From(bench.x, bench.y, bench.z) < 0.8f).Select(s => s.Name));
            Func<int> there = () => things.Friend.Count(s => s.Drawn && names.Contains(s.Name) && s.From(bench.x, bench.y, bench.z) < 1.5f);
            int had = there();
            RoundCheck("V01a", "before the map the friend sees the bench", had > 0, $"{had} there: {string.Join(" ", names.ToArray())}");
            if (had == 0) yield break;
            Layer layer = null;
            yield return RwLoad("V01", map, "Own island", l => layer = l, ok);
            if (!ok.Ok) yield break;
            try
            {
                yield return Wait(3f);
                yield return FrList("V01", bench, 2f, things);
                if (!things.Ok) yield break;
                RoundCheck("V01b", "the deleted bench goes for the friend", there() == 0, $"{there()} there");
                yield return FrLeave("V01", 5, ok);
                if (!ok.Ok) yield break;
                yield return FrBack("V01c", ok);
                if (!ok.Ok) yield break;
                yield return FrPut(FrRemote, bench + new Vector3(0f, 1f, 4f));
                yield return Wait(8f);
                yield return FrList("V01", bench, 2f, things);
                if (!things.Ok) yield break;
                RoundCheck("V01c", "it stays away after joining again", there() == 0, $"{there()} there");
            }
            finally { Overlay.UnloadLayer(layer, "the row ends"); }
            yield return Wait(8f);
            yield return FrList("V01", bench, 2f, things);
            if (things.Ok) RoundCheck("V01d", "and comes back once", there() == had, $"{there()} there, {had} before");
        }

        // ------------------------------------------------------------------ V08: own island maps, and refused files

        private IEnumerator Row_V08(Outcome o)
        {
            var ok = new Outcome();
            yield return FrWorld("V08", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            yield return FrPutAll(FrRunway + new Vector3(0f, 1f, -20f));
            foreach (var (mode, name, sub) in new[] { ("race:race", "race_island", "a"), ("tag:tag", "tag_island", "b") })
            {
                var map = FrRead("V08", FrText("V08", name));
                if (map == null) continue;
                yield return FrGame("V08" + sub, mode, "file:" + name, ok);
                if (!ok.Ok) continue;
                var starts = map.Items.Where(i => i.Key == "marker.start").Select(i => RundPoint(i.Pos)).ToList();
                var them = FrRemote;
                RoundCheck("V08" + sub, $"{mode} on the own map: the friend is at a start place",
                    FrWell(them) && starts.Any(s => Vector3.Distance(s, them.Position.Value) < 6f), FrHow(them));
                yield return FrFeet("V08" + sub, "the friend's PC has them there too");
                yield return RoundAt("V08 " + mode, new Outcome());
                yield return FrTheirs("V08p" + sub, "RoundPlayOn", mode, "file:" + name);
                yield return FrStop("V08");
                yield return FrSame("V08" + sub, mode + ": afterwards the friend's list is the host's", FrRunway, 60f);
            }
            foreach (var (mode, name, sub) in new[] { ("race:race", "bad_broken", "c"), ("football:football", "bad_nofield", "d") })
            {
                bool took = FrStart(this, mode, "file:" + name, out var why);
                yield return Wait(10f);
                RoundCheck("V08" + sub, $"{name} is refused by {mode}, with a reason, and nothing is left",
                    RoundGame.Running == null && RoundGame.Loaded == null && (took || !string.IsNullOrEmpty(why)),
                    $"started {took}, '{why}', running {RoundGame.Running != null}, loaded {RoundGame.Loaded != null}");
                if (RoundGame.Running != null || RoundGame.Loaded != null) yield return FrStop("V08");
            }
        }

        // ------------------------------------------------------------------ V11: far from the host

        private IEnumerator Row_V11(Outcome o)
        {
            var ok = new Outcome();
            yield return FrWorld("V11", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            var at = FrRunway + new Vector3(0f, 0f, 25f);
            foreach (var p in Net.LocalPlayers.ToList()) yield return FrPut(p, FrFar);
            yield return FrPut(FrRemote, FrRunway + new Vector3(0f, 1f, -30f));
            yield return Wait(5f);
            foreach (var (name, count, sub) in new[] { ("n100", 100, "a"), ("n500", 500, "b") })
            {
                var map = FrIsland("V11", name, name + "_island");
                if (map == null) continue;
                var before = new FrThings();
                yield return FrList("V11" + sub, at, 60f, before);
                if (!before.Ok) yield break;
                Layer layer = null;
                yield return RwLoad("V11", map, name, l => layer = l, ok);
                if (!ok.Ok) continue;
                try
                {
                    yield return Wait(10f);
                    var things = new FrThings();
                    yield return FrList("V11" + sub, at, 60f, things);
                    if (!things.Ok) yield break;
                    int missing = FriendRules.NotThere(FrPlaces(map), things.Friend, 2.5f);
                    RoundCheck("V11" + sub, $"{count} objects are there for the friend with the host over 300 m away", missing == 0,
                        $"{missing} places empty; host at {Net.LocalPlayers.First().Position}");
                    if (name != "n100") continue;
                    yield return FrPut(FrRemote, FrFar + Vector3.forward * 5f);
                    yield return Wait(15f);
                    yield return FrPut(FrRemote, FrRunway + new Vector3(0f, 1f, -30f));
                    yield return Wait(15f);
                    yield return FrList("V11c", at, 60f, things);
                    if (!things.Ok) yield break;
                    missing = FriendRules.NotThere(FrPlaces(map), things.Friend, 2.5f);
                    RoundCheck("V11c", "the friend goes away and back: the square's things are there again, once",
                        missing == 0 && things.Friend.Count(s => s.Drawn) <= before.Friend.Count(s => s.Drawn) + count,
                        $"{missing} places empty, {things.Friend.Count(s => s.Drawn)} things, {before.Friend.Count(s => s.Drawn)} before");
                }
                finally { Overlay.UnloadLayer(layer, "the row ends"); }
                yield return Wait(8f);
            }
            yield return FrSame("V11d", "afterwards the friend's list is the host's", at, 60f);
            yield return FrGarage(at);
        }

        /// <summary>Yes or no, both are an answer: only a friend that doesn't answer is red.</summary>
        private IEnumerator FrGarage(Vector3 at)
        {
            // every_kind is an island map, so it is used where it is.
            var map = FrRead("V11", FrText("V11", "every_kind"));
            var door = map?.Items.FirstOrDefault(i => i.Name != null && i.Name.IndexOf("garage", StringComparison.OrdinalIgnoreCase) >= 0);
            if (door == null) { Skip("V11e", "not built: a garage door in every_kind"); yield break; }
            Layer layer = null;
            var ok = new Outcome();
            yield return RwLoad("V11e", map, "Every kind", l => layer = l, ok);
            if (!ok.Ok) yield break;
            try
            {
                var place = RundPoint(door.Pos);
                yield return FrPut(FrRemote, place + new Vector3(0f, 1f, -2f));
                yield return Wait(5f);
                var ask = FormattableString.Invariant($"door:{place.x:F1}:{place.z:F1}");
                var before = new FriendReply();
                yield return FrAsk("V11e", ask, before);
                if (!before.Ok) yield break;
                var reply = new FriendReply();
                foreach (var order in new[] { "go:0:20:1", "grab", "go:180:20:2", "letgo" })
                {
                    yield return FrAsk("V11e", order, reply);
                    if (!reply.Ok) yield break;
                }
                yield return Wait(3f);
                var after = new FriendReply();
                yield return FrAsk("V11e", ask, after);
                if (after.Ok) RoundCheck("V11e", "the garage door by the friend's hand was tried (both answers are fine)", true,
                    $"before '{before.Text}', after '{after.Text}'");
            }
            finally { Overlay.UnloadLayer(layer, "the row ends"); }
            yield return Wait(4f);
        }

        // ------------------------------------------------------------------ V13: own maps on the lawn

        private IEnumerator Row_V13(Outcome o)
        {
            var ok = new Outcome();
            yield return FrLawn("V13", ok);
            if (!ok.Ok) yield break;
            float ground = Net.LocalPlayers.First().Position?.y ?? 21f;
            var walls = FrRead("V13", FrText("V13", "tower60"));
            if (walls == null) yield break;
            Layer layer = null;
            yield return RwLoad("V13", walls, "Tower60", l => layer = l, ok);
            if (!ok.Ok) yield break;
            Overlay.UnloadLayer(layer, "the row");
            yield return Wait(3f);
            yield return FrGame("V13a", "race:race", "file:race_lawn", ok);
            if (!ok.Ok) yield break;
            yield return FrFeet("V13a", "the race starts on the lawn 3 s after a map with walls, the friend standing");
            yield return FrLeave("V13", 5, ok);
            if (!ok.Ok) yield break;
            yield return FrBack("V13b", ok);
            if (!ok.Ok) yield break;
            yield return FrSame("V13b", "a friend who joins in a round has the host's things", FrLawnMid, 60f);
            yield return RoundAt("V13 race", new Outcome());
            var reply = new FriendReply();
            yield return FrAsk("V13c", "leave:2", reply);
            if (!reply.Ok) yield break;
            yield return FrStop("V13");
            yield return FrBack("V13c", ok);
            if (!ok.Ok) yield break;
            yield return FrSame("V13c", "a friend who joins during an unload has the host's things", FrLawnMid, 60f);
            yield return FrFeet("V13c", "and stands on the lawn", ground);
            yield return FrTheirs("V13v", "RoundVoteBetween", new[] { "race:race", "football:football" }, new[] { "file:race_lawn", "file:football_lawn" });
            if (RoundGame.Running != null || RoundGame.Loaded != null) yield return FrStop("V13");
            yield return FrGame("V13d", "football:football", "file:football_lawn", ok);
            if (!ok.Ok) yield break;
            yield return FrSame("V13d", "football on the own map: the friend has the host's things", FrLawnMid, 60f);
            yield return FrStop("V13");
        }

        // ------------------------------------------------------------------ V14: what happens at an unload

        private IEnumerator Row_V14(Outcome o)
        {
            var ok = new Outcome();
            yield return FrWorld("V14", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            yield return FrPutAll(FrRunway + new Vector3(0f, 1f, -30f));
            var tower = FrIsland("V14", "tower60", "tower_island");
            var second = FrIsland("V14", "start20", "start_island");
            if (tower == null || second == null) yield break;
            yield return FrPack("V14", ok);
            if (!ok.Ok) yield break;
            float top = FrRunway.y + 60f;
            var roof = new Vector3(620f, top + 1f, -1175f);
            float ground = FrRunway.y;

            foreach (var (mode, seated, sub, text) in new[]
            {
                ("round:walk", false, "a", "standing on the tower at the unload"),
                ("round:walk", true, "b", "sitting in the car on the tower at the unload"),
                ("round:podium", false, "c", "on_stop up to a podium on the map"),
            })
            {
                yield return FrGame("V14" + sub, mode, "file:tower_island", ok);
                if (!ok.Ok) continue;
                yield return FrPut(FrRemote, roof);
                if (seated)
                {
                    var car = UnityEngine.Object.FindObjectsOfType<PlayerVehicle>().Where(v => v && v.transform.position.y > top - 3f)
                        .OrderBy(v => Vector3.Distance(v.transform.position, roof)).FirstOrDefault();
                    var them = FrRemote;
                    if (car != null && them != null) them.EnterVehicle(this, car.gameObject, ModVehicleSeat.Driver, r => { });
                    yield return Until(() => FrRemote?.IsSeated == true, 20f, ok);
                    if (!ok.Ok) { RoundCheck("V14b", "the friend sits in the tower's car", false, FrHow(FrRemote)); yield return FrStop("V14"); continue; }
                }
                yield return Wait(3f);
                yield return FrStop("V14");
                var after = FrRemote;
                RoundCheck("V14" + sub, text + ": the friend ends on the ground, well",
                    FrWell(after) && Mathf.Abs(after.Position.Value.y - ground) < 4f && (!seated || after.IsSeated != true), FrHow(after));
                yield return FrFeet("V14" + sub, text + ": the friend's PC agrees");
            }

            yield return FrGame("V14d", "round:walk", "file:tower_island", ok);
            if (!ok.Ok) yield break;
            yield return FrTheirs("V14d", "RoundSwitchWatch");
            RoundGame.StopMode(this, "game A ends");
            bool started = FrStart(this, "round:walk", "file:start_island", out var why);   // the same frame
            yield return Wait(20f);
            var friend = FrRemote;
            RoundCheck("V14d", "game A ends and B starts in the same frame: the friend is on B's map", started && RoundGame.Loaded != null
                && FrWell(friend) && Mathf.Abs(friend.Position.Value.y - (FrRunway.y + 20f)) < 4f, $"started {started} '{why}', {FrHow(friend)}");
            yield return FrTheirs("V14d", "RoundSwitchGap", "V14d", "round:walk");
            yield return FrSame("V14d", "and has the host's things", FrRunway + new Vector3(0f, 0f, 25f), 60f);
            yield return FrStop("V14");
        }

        // ------------------------------------------------------------------ V15: the list against the file, and the longest frame

        private IEnumerator Row_V15(Outcome o)
        {
            var ok = new Outcome();
            yield return FrWorld("V15", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            var at = FrRunway + new Vector3(0f, 0f, 25f);
            yield return FrPutAll(FrRunway + new Vector3(0f, 1f, -30f));
            var map = FrIsland("V15", "n500", "n500_island");
            if (map == null) yield break;
            Layer layer = null;
            yield return RwLoad("V15", map, "N500", l => layer = l, ok);
            if (!ok.Ok) yield break;
            var reply = new FriendReply();
            try
            {
                yield return Wait(10f);
                var things = new FrThings();
                yield return FrList("V15g", at, 60f, things);
                if (!things.Ok) yield break;
                int missing = FriendRules.NotThere(FrPlaces(map), things.Friend, 2.5f);
                RoundCheck("V15g", "the friend's list has all 500 of the file", missing == 0, $"{missing} places empty");
                yield return FrAsk("V15h", "frame:start", reply);
                if (!reply.Ok) yield break;
            }
            finally { Overlay.UnloadLayer(layer, "the row ends"); }
            yield return Wait(15f);
            yield return FrAsk("V15h", "frame:stop", reply);
            if (!reply.Ok) yield break;
            var frames = FriendRules.Frames(reply.Lines);
            RoundCheck("V15h", "the friend's longest frame while 500 go is measured", frames != null, reply.Text);
            if (frames != null) Info($"V15: longest frame on the friend's PC while 500 go: {frames.Value.Worst} ms of {frames.Value.Frames} frames");
        }

        // ------------------------------------------------------------------ V16: leaving and quitting with a map

        private string FrSaved()
        {
            _store = (ModWorldStore)OverlayStore.GetValue(null);
            if (_store == null) return null;
            var path = StorePath();
            return File.Exists(path) ? File.ReadAllText(path) : "";
        }

        // A chair built by the host stays for a friend without mods while a game mode keeps the host's Build Mode closed.
        private IEnumerator Row_V19(Outcome o)
        {
            var ok = new Outcome();
            yield return FrWorld("V19", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            var me = Player(0);
            var friend = FrRemote;
            if (me?.Position == null || friend == null) { RoundCheck("V19a", "host and friend are in the world", false, FrHow(friend)); yield break; }
            var start = me.Position.Value;
            var spot = Ground(start.x, start.z + 4f) ?? start + Vector3.forward * 4f;
            yield return FrPut(friend, start + Vector3.right * 3f);
            var chair = RunaSafe("chair");
            bool noMenu = BuildMode.NoMenuAtStart;
            ModWorldObject built = null;
            ModGameModeHold hold = null;
            BuildMode.NoMenuAtStart = true;
            try
            {
                BuildMode.Start(me);
                yield return Wait(0.8f);
                if (!Flying(me)) { RoundCheck("V19a", "the host is building", false, RundWhy(me)); yield break; }
                BuildMode.Take(me, chair.Key);
                var held = new Outcome();
                yield return Until(() => BuildMode.HeldBy(me) != null, 30f, held);
                built = BuildMode.HeldBy(me);
                yield return RundCamera(me, spot + new Vector3(0f, 3f, -3f), spot, "V19");
                yield return Wait(1f);
                yield return PressHold(me, ModFlyButton.Use, 0.1f);
                yield return Wait(3f);
                bool down = built != null && built.IsValid && BuildMode.HeldBy(me) == null;
                RoundCheck("V19a", "the host puts a chair down", down, RundWhy(me));
                if (!down) yield break;
                var at = built.GameObject.transform.position;
                var things = new FrThings();
                yield return FrSame("V19b", "the friend sees it", at, 3f, things);
                if (!things.Ok) yield break;
                bool Sees() => things.Friend != null && things.Friend.Any(s => s.Drawn && s.From(at.x, at.y, at.z) < 1f);
                RoundCheck("V19b", "with the chair among the things", Sees(), $"{things.Friend.Count} things at {at:F1}");

                hold = ModGameMode.Begin(this, MxMode("Test V19"), out var why);
                if (hold == null) { RoundCheck("V19c", "the test starts a game mode", false, why); yield break; }
                yield return Wait(2f);
                RoundCheck("V19c", "the host's Build Mode is closed", MxOut(me), MxHow(me));
                yield return FrSame("V19d", "while it's closed the friend's list is still the host's", at, 3f, things);
                if (things.Ok) RoundCheck("V19d", "and the chair is in it", Sees(), $"{things.Friend.Count} things at {at:F1}");
            }
            finally
            {
                hold?.Dispose();
                BuildMode.NoMenuAtStart = noMenu;
                BuildMode.CameraOf(me)?.Stop();
                if (built != null && built.IsValid) Overlay.Delete(built);
            }
            yield return Wait(2f);
        }

        private IEnumerator Row_V16(Outcome o)
        {
            var ok = new Outcome();
            yield return FrWorld("V16", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            string saved = FrSaved();
            RoundCheck("V16", "the island world's file can be read", saved != null);
            yield return FrLawn("V16", ok);
            if (!ok.Ok) yield break;
            var lawn = new FrThings();
            yield return FrList("V16", FrLawnMid, 60f, lawn);
            var map = FrRead("V16", FrText("V16", "tower60"));
            if (map == null || !lawn.Ok) yield break;
            Layer layer = null;
            yield return RwLoad("V16", map, "Tower60", l => layer = l, ok);
            if (!ok.Ok) yield break;
            yield return FrPutAll(new Vector3(0f, 81f, 27f));
            yield return FrWorld("V16a", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            RoundCheck("V16a", "the host leaves for the island with the friend on the tower: the map is gone, the friend is well",
                RoundGame.Loaded == null && FrWell(FrRemote), $"loaded {RoundGame.Loaded != null}, {FrHow(FrRemote)}");
            yield return FrFeet("V16a", "the friend's PC has them on the island's ground");
            yield return FrLawn("V16b", ok);
            if (!ok.Ok) yield break;
            var again = new FrThings();
            yield return FrSame("V16b", "back on the lawn the friend's list is the host's", FrLawnMid, 60f, again);
            if (again.Ok) RoundCheck("V16b", "and as before the map", FriendRules.Differ(lawn.Friend, again.Friend, 1.5f) == null,
                FriendRules.Differ(lawn.Friend, again.Friend, 1.5f));
            yield return FrWorld("V16c", WorldKind.Island, ok);
            if (!ok.Ok) yield break;
            RoundCheck("V16c", "the island world's file is as before", FrSaved() == saved);

            var own = FrRead("V16", FrText("V16", "n30_island"));
            if (own == null) yield break;
            yield return RwLoad("V16d", own, "N30 island", l => layer = l, ok);
            if (!ok.Ok) yield break;
            // The friend's last row: they are sent home before the host quits.
            var reply = new FriendReply();
            yield return FrAsk("V16d", "quit", reply);
            var reload = new Outcome();
            yield return ReloadWorld(reload);
            yield return Wait(10f);
            RoundCheck("V16d", "the host quits with a map loaded and opens the world again: no map, its file as before",
                RoundGame.Loaded == null && FrSaved() == saved, $"loaded {RoundGame.Loaded != null}, reload {reload.Ok} {reload.Detail}");
        }
    }
}
