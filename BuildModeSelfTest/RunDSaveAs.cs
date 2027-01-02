// M30 of the shared round : "Save this world as a map". Map Overlay's call is reached by name, as an
// older Map Overlay doesn't have it: without it the row is a SKIP. "rund mods:build s:saveas" runs it alone.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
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
        private IEnumerator Row_M30(Outcome o)
        {
            const BindingFlags statics = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
            var save = typeof(Overlay).GetMethod("SaveAsMap", statics);
            var count = typeof(Overlay).GetMethod("MapCounts", statics);
            if (save == null || count == null) { Skip("M30a: Save this world as a map", "not built"); yield break; }
            var ready = new Outcome();
            yield return RwOpen("M30", ready);
            if (!ready.Ok) yield break;
            var folder = (string)typeof(Overlay).GetProperty("MapsFolder", statics)?.GetValue(null, null);
            // Never into the player's own maps.
            if (folder == null || !folder.Contains("maps-e")) { Check("M30a: the maps folder is the test's own", false, folder ?? "none"); yield break; }
            var at = new Outcome();
            yield return RundOpenGround("M30", at);
            if (!at.Ok) yield break;
            var p = Player(0);
            const string block = "rw-saved", other = "rw-deleted";
            var spot = _field + new Vector3(6f, 0.1f, 0f);
            var records = new StringBuilder(RunaLine(block, Overlay.FoamBlock, "Foam Block", spot));
            records.Append(',').Append(RunaLine(other, Overlay.FoamBlock, "Foam Block", spot + new Vector3(0f, 0f, 4f)));
            UseFile(WithRecords(RundEmpty(), records));
            var come = new Outcome();
            yield return Until(() => RundLive(block) != null && RundLive(other) != null, 20f, come);
            Overlay.DeleteMany(new[] { other }, "self-test", p);
            // One of the island's own, so that the counts have both kinds: the bench of the round's map, as it stands there.
            var island = RwMap("M30", "own_island");
            if (island == null) yield break;
            var bench = island.Items.First(r => r.Deleted);
            _store.Flush();
            var with = MapFile.Parse(File.ReadAllText(_file));
            with.Items.Add(bench);
            UseFile(with.Write());
            yield return Wait(4f);

            var counts = new object[] { 0, 0 };
            count.Invoke(null, counts);
            Check("M30a: the counts are one object put there and one change to the island's own", (int)counts[0] == 1 && (int)counts[1] == 1,
                $"{counts[0]} objects, {counts[1]} island changes, {RunaRecords().Count} records");
            var bytes = FlBytes();
            var first = new object[] { "Round save", "self-test", null };
            var why = (string)save.Invoke(null, first);
            var path = (string)first[2];
            bool there = why == null && path != null && File.Exists(path) && Path.GetFullPath(path).StartsWith(Path.GetFullPath(folder), StringComparison.OrdinalIgnoreCase);
            Check("M30b: it's saved as a file in the maps folder", there, why ?? path);
            var second = new object[] { "Round save", "self-test", null };
            var whyAgain = (string)save.Invoke(null, second);
            var path2 = (string)second[2];
            Check("M30c: a second one gets (2)", whyAgain == null && path2 != null && path2 != path && Path.GetFileName(path2).Contains("(2)"),
                whyAgain ?? Path.GetFileName(path2 ?? "none"));
            var now = FlBytes();
            Check("M30d: the world's own file is the same, byte for byte", now.SequenceEqual(bytes), $"{now.Length} bytes, were {bytes.Length}");
            if (there)
            {
                var map = MapFile.ReadMap(File.ReadAllText(path), out var problem);
                Check("M30e: the file is a map of the island with both things and its title",
                    map != null && map.World == MapFile.Island && map.Items.Count == 2 && map.Title == "Round save",
                    map == null ? problem : $"{map.World}, {map.Items.Count} items, '{map.Title}'");
                // Over an empty world: a map whose things are there already isn't loaded.
                UseFile(RundEmpty());
                yield return Wait(4f);
                if (map != null)
                {
                    Layer layer = null;
                    var loaded = new Outcome();
                    yield return RwLoad("M30", map, "Round save", l => layer = l, loaded);
                    if (loaded.Ok)
                    {
                        var live = layer.Items.Where(r => !r.Deleted).Select(r => RundLive(r.Id)).ToList();
                        Check("M30f: it opens as a map, the object where it was",
                            live.Count == 1 && live[0] != null && Vector3.Distance(live[0].GameObject.transform.position, spot) < 1f,
                            $"{live.Count(l => l != null)} of {live.Count} there");
                        var gone = new Outcome();
                        yield return RwUnload(layer, gone);
                    }
                }
            }
            foreach (var file in new[] { path, path2 })
                if (file != null && file.Contains("maps-e") && File.Exists(file)) File.Delete(file);
            yield return RundAfter(RundKeysNumber);
        }
    }
}
