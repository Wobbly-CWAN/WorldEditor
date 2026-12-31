// Migration test (old version builds, new version opens), shared by both launches: what stands (dump), the pictures, and what works.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using BepInEx;
using MapOverlay;
using ModdingToolkit;
using ModdingToolkit.Testing;
using UnityEngine;
using BuildModeMod;

namespace BuildModeSelfTest
{
    public partial class SelfTest
    {
        private static readonly Vector3 MigShore = new Vector3(516f, 0f, 871f);

        private static string MigDir
        {
            get
            {
                var dir = Path.Combine(Paths.GameRootPath, "BuildModeSelfTest-shots");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }

        private static string MigN(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
        private static string MigV(Vector3 v) => $"{MigN(v.x)},{MigN(v.y)},{MigN(v.z)}";
        private static string MigClean(string s) => (s ?? "-").Replace("\t", " ").Replace("\r", " ").Replace("\n", " ");

        private static string MigHash(string file)
        {
            using (var sha = System.Security.Cryptography.SHA256.Create())
            using (var s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>The map file, the slot's other files and the mods' configs, hashed; the map file copied.</summary>
        private void MigFiles(string stage)
        {
            _store.Flush();
            File.Copy(_file, Path.Combine(MigDir, $"mig-{stage}.wobblymap"), true);
            MigHashes(stage, Path.GetDirectoryName(Path.GetDirectoryName(_file)));
        }

        private void MigHashes(string stage, string slot)
        {
            var lines = new List<string>();
            foreach (var f in Directory.GetFiles(slot, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.Ordinal))
                lines.Add($"{MigHash(f)}  {f.Substring(slot.Length + 1).Replace('\\', '/')}");
            var cfg = Path.Combine(Paths.ConfigPath, "cwan.buildmode.cfg");
            if (File.Exists(cfg))
            {
                lines.Add($"{MigHash(cfg)}  config/cwan.buildmode.cfg");
                File.Copy(cfg, Path.Combine(MigDir, $"mig-{stage}-buildmode.cfg"), true);
            }
            File.WriteAllLines(Path.Combine(MigDir, $"mig-{stage}.sha256"), lines.ToArray());
            foreach (var l in lines.Where(l => l.Contains("wobblymap") && !l.Contains("backups") || l.Contains("config/")))
                Info($"[mig] {stage} {l}");
        }

        private List<ModWorldObject> MigLive()
        {
            var all = new List<ModWorldObject>();
            all.AddRange(ModWorldObjects.All);
            all.AddRange(NewOnes());
            all.AddRange(RunaBuilt().All.Select(p => p.Value));
            return all.Where(o => o != null && o.IsValid).Distinct().ToList();
        }

        private static int MigCluster(float[] pos, Vector3[] anchors)
        {
            int best = 0;
            for (int i = 1; i < anchors.Length; i++)
                if (Flat2(new Vector3(pos[0], 0f, pos[2]), anchors[i]) < Flat2(new Vector3(pos[0], 0f, pos[2]), anchors[best])) best = i;
            return best;
        }

        private Vector3[] MigAnchors() => new[] { new Vector3(Far.x, 0f, Far.y), new Vector3(CouchAt.x, 0f, CouchAt.z), MigShore };

        /// <summary>The player on their feet by that cluster, in Build Mode.</summary>
        private IEnumerator MigGo(int cluster, Outcome result)
        {
            var p = Player(0);
            result.Ok = false;
            BuildMode.CameraOf(p)?.Stop();
            KitProbe.Window(p)?.Close();
            ModMenu.Close(p);
            yield return EndCamera();
            var reached = new Outcome();
            if (cluster == 1) yield return GoHome(reached);
            else
            {
                var at = cluster == 0 ? new Vector3(Far.x, 0f, Far.y) : MigShore + Vector3.right * 3f;
                yield return Travel(at.x, at.z, () => Ground(at.x, at.z), reached);
            }
            if (!reached.Ok) { Check($"mig: cluster {cluster} is reached", false, reached.Detail); yield break; }
            yield return Wait(3f);
            yield return Begin(p, result);
            if (!result.Ok) Check($"mig: Build Mode at cluster {cluster}", false, Overlay.WhyNot ?? "-");
        }

        /// <summary>One line a field: record id, field, value. Every record of the file, and what stands for it.</summary>
        private IEnumerator MigDump(string stage)
        {
            var lines = new List<string>();
            _store.Flush();
            var records = RunaRecords();
            var anchors = MigAnchors();
            void Add(string id, string field, string value) => lines.Add($"{id}\t{field}\t{MigClean(value)}");
            Add("#file", "records", records.Count.ToString());
            Add("#file", "deleted", records.Count(r => r.Deleted).ToString());
            foreach (var kind in records.GroupBy(r => r.Kind).OrderBy(g => g.Key)) Add("#file", "kind " + kind.Key, kind.Count().ToString());
            int compared = 0, standing = 0;
            var missing = new List<string>();
            for (int cluster = 0; cluster < anchors.Length; cluster++)
            {
                var mine = records.Where(r => MigCluster(r.Pos ?? r.At ?? new[] { 0f, 0f, 0f }, anchors) == cluster).ToList();
                if (mine.Count == 0) continue;
                var there = new Outcome();
                yield return MigGo(cluster, there);
                if (!there.Ok) continue;
                var wanted = mine.Where(r => !r.Deleted).Select(r => r.Id).ToList();
                var all = new Outcome();
                yield return Until(() => { var ids = new HashSet<string>(MigLive().Select(Overlay.IdFor).Where(i => i != null)); return wanted.All(ids.Contains); }, 60f, all);
                yield return Wait(5f);
                var live = MigLive().Select(o => (Id: Overlay.IdFor(o), O: o)).Where(x => x.Id != null).ToList();
                foreach (var r in mine)
                {
                    compared++;
                    Add(r.Id, "kind", r.Kind);
                    Add(r.Id, "key", r.Key);
                    Add(r.Id, "name", r.Name);
                    Add(r.Id, "record", r.Line.Trim().TrimEnd(','));
                    var here = live.Where(x => x.Id == r.Id).Select(x => x.O).ToList();
                    Add(r.Id, "copies", here.Count.ToString());
                    if (r.Deleted)
                    {
                        var at = r.At == null ? Vector3.zero : RundPoint(r.At);
                        int originals = MigLive().Count(o => o.Origin.PrefabId == r.Key && Vector3.Distance(o.GameObject.transform.position, at) < 0.5f);
                        Add(r.Id, "originals standing", originals.ToString());
                        continue;
                    }
                    if (here.Count == 0) { missing.Add($"{r.Name} {r.Id}"); continue; }
                    standing++;
                    var o = here[0];
                    var t = o.GameObject.transform;
                    Add(r.Id, "pos", MigV(t.position));
                    Add(r.Id, "rot", $"{MigN(t.rotation.x)},{MigN(t.rotation.y)},{MigN(t.rotation.z)},{MigN(t.rotation.w)}");
                    Add(r.Id, "scale", MigV(t.lossyScale));
                    var solid = o.GameObject.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToList();
                    Add(r.Id, "colliders", solid.Count.ToString());
                    if (solid.Count > 0)
                    {
                        var b = solid[0].bounds;
                        foreach (var c in solid.Skip(1)) b.Encapsulate(c.bounds);
                        Add(r.Id, "solid centre", MigV(b.center));
                        Add(r.Id, "solid size", MigV(b.size));
                    }
                    var drawn = o.GameObject.GetComponentsInChildren<Renderer>().Where(c => c.enabled).ToList();
                    Add(r.Id, "drawn", drawn.Count > 0 ? "yes" : "no");
                    if (drawn.Count > 0)
                    {
                        var b = drawn[0].bounds;
                        foreach (var c in drawn.Skip(1)) b.Encapsulate(c.bounds);
                        Add(r.Id, "drawn top", MigN(b.max.y));
                        Add(r.Id, "drawn bottom", MigN(b.min.y));
                    }
                    int parts = Overlay.ColourParts(o);
                    Add(r.Id, "colour parts", parts.ToString());
                    for (int part = 1; part <= parts; part++)
                    {
                        var c = Overlay.ShownColour(o, part);
                        Add(r.Id, "colour " + part, c.HasValue ? $"{c.Value.r},{c.Value.g},{c.Value.b},{c.Value.a}" : "-");
                    }
                    Add(r.Id, "fixed", o.IsFixed.ToString());
                    Add(r.Id, "spawned", o.IsSpawned.ToString());
                    Add(r.Id, "moving bodies", o.GameObject.GetComponentsInChildren<Rigidbody>().Count(x => !x.isKinematic).ToString());
                    Add(r.Id, "can change", Overlay.CanChange(o).ToString());
                    Add(r.Id, "why locked", Overlay.WhyLocked(o));
                    Add(r.Id, "switched on", Overlay.IsSwitchOn(r.Id).ToString());
                }
                var orphans = MigLive().Where(o => o.IsPlain && Overlay.IdFor(o) == null).Count();
                Add("#cluster" + cluster, "parts of ours without a record", orphans.ToString());
                BuildMode.CameraOf(Player(0))?.Stop();
            }
            // The squares left behind are still going: their things read Waiting until they are gone.
            var settled = new Outcome();
            yield return Until(() => Overlay.Changes.All(c => c.Status == OverlayStatus.Away || c.Status == OverlayStatus.Applied), 60f, settled);
            Check($"mig {stage}: the list of changes settled within 60 s (all Away or Applied)", settled.Ok, settled.Ok ? $"after {settled.Seconds:F1} s"
                : "still unsettled: " + string.Join(", ", Overlay.Changes.Where(c => c.Status != OverlayStatus.Away && c.Status != OverlayStatus.Applied).Select(c => $"{c.Name} {c.Status}").ToArray()));
            yield return Wait(10f);
            Add("#world", "list settled", settled.Ok.ToString());
            foreach (var c in Overlay.Changes) Add("#change " + c.Name + " " + (c.Deleted ? "deleted" : "changed"), "status " + c.Status, "1");
            Add("#world", "protected", Overlay.Protected.ToString());
            Add("#world", "problem", Overlay.Problem);
            foreach (var type in new[] { typeof(BuildMenu), typeof(ColourWindow) })
            {
                var saved = (BepInEx.Configuration.ConfigEntry<string>[])type.GetField("Saved", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);
                for (int i = 0; i < saved.Length; i++) Add("#cfg", $"{type.Name} {i + 1}", saved[i].Value);
            }
            File.WriteAllLines(Path.Combine(MigDir, $"mig-{stage}.tsv"), lines.ToArray());
            Info($"[mig] {stage}: {compared} records compared, {standing} standing, {records.Count(r => r.Deleted)} deleted");
            Check($"mig {stage}: every record stands (none missing), more than none compared", compared > 0 && missing.Count == 0,
                $"{compared} compared, missing {missing.Count}: {string.Join("; ", missing.Take(8).ToArray())}");
        }

        // ------------------------------------------------------------------ pictures

        private IEnumerator MigViews(string stage)
        {
            var records = RunaRecords().Where(r => !r.Deleted && r.Pos != null).ToList();
            var anchors = MigAnchors();
            var floors = records.Where(r => r.Kind == MapItem.Shape && r.Key == "floor" && MigCluster(r.Pos, anchors) == 0)
                .Select(r => RundPoint(r.Pos)).ToList();
            if (floors.Count == 0) { Check("mig views: there are floors", false); yield break; }
            var centre = floors.Aggregate(Vector3.zero, (a, b) => a + b) / floors.Count;
            float low = floors.Min(f => f.y);
            centre.y = low;
            var down = floors.Where(f => f.y < low + 1f).OrderByDescending(f => f.x).ThenBy(f => f.z).First();
            var up = floors.OrderByDescending(f => f.y).ThenByDescending(f => f.x).ThenBy(f => f.z).First();
            var sea = records.Where(r => r.Key == "deck").Select(r => RundPoint(r.Pos)).ToList();
            var there = new Outcome();
            yield return MigGo(0, there);
            BuildMode.CameraOf(Player(0))?.Stop();
            yield return SetHour(90f);
            var weather = FindWeathers("mig");
            SetWeather(weather.Clear);
            yield return Wait(6f);
            var views = new List<(string, Vector3, Vector3)>
            {
                ("1-front", centre + new Vector3(3f, 9f, -24f), centre + Vector3.up * 2f),
                ("2-back", centre + new Vector3(-3f, 9f, 24f), centre + Vector3.up * 2f),
                ("3-downstairs", down + new Vector3(1.4f, 1.9f, -1.4f), down + new Vector3(-2.5f, 1.2f, 3f)),
                ("4-upstairs", up + new Vector3(1.4f, 1.9f, -1.4f), up + new Vector3(-2.5f, 0.8f, 3f)),
            };
            foreach (var (name, from, at) in views)
            {
                yield return Look("mig", from, at, 2f);
                yield return Shot($"mig-{stage}-{name}");
            }
            yield return EndCamera();
            if (sea.Count > 0)
            {
                yield return MigGo(2, there);
                BuildMode.CameraOf(Player(0))?.Stop();
                var mid = sea.Aggregate(Vector3.zero, (a, b) => a + b) / sea.Count;
                yield return SetHour(90f);
                yield return Wait(6f);
                yield return Look("mig", mid + new Vector3(22f, 12f, 20f), mid, 3f);
                yield return Shot($"mig-{stage}-5-sea");
                yield return EndCamera();
            }
        }

        // ------------------------------------------------------------------ what works

        private IEnumerator MigWorks(string stage)
        {
            var records = RunaRecords().Where(r => !r.Deleted && r.Pos != null).ToList();
            var anchors = MigAnchors();
            var there = new Outcome();
            yield return MigGo(0, there);
            if (!there.Ok) yield break;
            var p = Player(0);
            var pc = LocalPc();
            yield return Wait(4f);
            _field = OnGround(new Vector3(Far.x, 40f, Far.y));
            var field = records.Where(r => MigCluster(r.Pos, anchors) == 0).ToList();

            // doors: walked into
            var walls = field.Where(r => r.Key == "wall.door").ToList();
            var doors = field.Where(r => Pieces.Find(r.Key)?.Role == 'D').ToList();
            Check($"mig works {stage}: there is a door", doors.Count > 0, $"{doors.Count}");
            if (doors.Count > 0)
            {
                yield return DoorOnFoot();
                foreach (var d in doors)
                {
                    var wall = walls.OrderBy(w => Vector3.Distance(RundPoint(w.Pos), RundPoint(d.Pos))).FirstOrDefault();
                    if (wall == null) continue;
                    yield return Guard($"mig works {stage}: door {d.Name}", DoorWalked(d.Id, wall.Id, Pieces.Find(d.Key), $"mig works {stage}, {d.Name}", 1f), 90f);
                }
            }

            // the button and its lamp
            var button = field.FirstOrDefault(r => r.Links != null && r.Links.Length > 0);
            Check($"mig works {stage}: there is a linked button", button != null);
            if (button != null)
            {
                string lamp = button.Links[0];
                yield return Wait(18f);   // a presser just arrived presses nothing for up to 15 s
                bool was = Overlay.IsSwitchOn(lamp);
                var pressed = new Outcome();
                yield return Guard($"mig works {stage}: the button", SwPress(button.Id, pressed), 90f);
                yield return Wait(2f);
                bool now = Overlay.IsSwitchOn(lamp);
                Check($"mig works {stage}: the button switches its lamp", pressed.Ok && now != was, $"pressed {pressed.Ok} {pressed.Detail}, on {was} then {now}");
                var live = RundLive(lamp);
                var lights = live == null ? 0 : live.GameObject.GetComponentsInChildren<Light>().Count(l => l.enabled && l.gameObject.activeInHierarchy);
                Info($"[mig] {stage}: the lamp is {(now ? "on" : "off")}, {lights} lights burning");
                Check($"mig works {stage}: the lamp has a light when on and none when off", now ? lights > 0 : lights == 0, $"on {now}, {lights} lights");
                yield return StandUp(pc, _field, _field + Vector3.forward);
                yield return Wait(3f);
                if (Overlay.IsSwitchOn(lamp) != was)
                {
                    yield return Guard($"mig works {stage}: the button back", SwPress(button.Id, pressed), 90f);
                    yield return Wait(2f);
                }
                now = Overlay.IsSwitchOn(lamp);
                live = RundLive(lamp);
                lights = live == null ? 0 : live.GameObject.GetComponentsInChildren<Light>().Count(l => l.enabled && l.gameObject.activeInHierarchy);
                Check($"mig works {stage}: pressed again, the lamp is as it was", now == was, $"on {now}, {lights} lights");
                yield return StandUp(pc, _field, _field + Vector3.forward);
            }

            // the spawn point brings you back
            var pad = field.FirstOrDefault(r => r.Key == "spawn");
            Check($"mig works {stage}: there is a spawn point", pad != null);
            if (pad != null)
            {
                BuildMode.CameraOf(p)?.Stop();
                var d = Expect(pc);
                yield return Die(d);
                Check($"mig works {stage}: a death ends on the spawn point", AtPad(d, RundPoint(pad.Pos)), Came(d, RundPoint(pad.Pos)));
                yield return Wait(2f);
            }

            // ramp, steps, stairs, floors and roof are solid: rays from above, and the character stands on floors and roof
            var solids = field.Where(x => x.Key == "ramp" || x.Key == "steps" || x.Key == "stairs" || x.Key == "floor" || x.Key == "roof" || x.Key == "roof.tile").ToList();
            var atSea = records.Where(x => (x.Key == "ramp" || x.Key == "steps") && MigCluster(x.Pos, anchors) == 2).ToList();
            foreach (var r in solids)
            {
                var o = RundLive(r.Id);
                if (o == null) continue;
                var cols = o.GameObject.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToList();
                if (cols.Count == 0) { Check($"mig works {stage}: {r.Key} {r.Id.Substring(0, 6)} is solid", false, "no colliders"); continue; }
                var b = cols[0].bounds;
                foreach (var c in cols.Skip(1)) b.Encapsulate(c.bounds);
                var start = new Vector3(b.center.x, b.max.y + 0.5f, b.center.z);
                var hits = Physics.RaycastAll(start, Vector3.down, b.size.y + 1f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.transform.IsChildOf(o.GameObject.transform)).ToList();
                Info($"[mig] {stage}: {r.Key} {r.Id.Substring(0, 6)} top under a ray at {(hits.Count == 0 ? "-" : MigN(hits.Max(h => h.point.y) - (float)r.Pos[1]))} from its pivot");
                Check($"mig works {stage}: {r.Key} {r.Id.Substring(0, 6)} is solid from above", hits.Count > 0);
            }
            if (atSea.Count > 0)
            {
                var sea = new Outcome();
                yield return MigGo(2, sea);
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(4f);
                foreach (var r in atSea)
                {
                    var o = RundLive(r.Id);
                    if (o == null) continue;
                    var cols = o.GameObject.GetComponentsInChildren<Collider>().Where(c => c.enabled && !c.isTrigger).ToList();
                    if (cols.Count == 0) { Check($"mig works {stage}: {r.Key} {r.Id.Substring(0, 6)} is solid", false, "no colliders"); continue; }
                    var b = cols[0].bounds;
                    foreach (var c in cols.Skip(1)) b.Encapsulate(c.bounds);
                    var start = new Vector3(b.center.x, b.max.y + 0.5f, b.center.z);
                    var hits = Physics.RaycastAll(start, Vector3.down, b.size.y + 1f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => h.collider.transform.IsChildOf(o.GameObject.transform)).ToList();
                    Info($"[mig] {stage}: {r.Key} {r.Id.Substring(0, 6)} top under a ray at {(hits.Count == 0 ? "-" : MigN(hits.Max(h => h.point.y) - (float)r.Pos[1]))} from its pivot");
                    Check($"mig works {stage}: {r.Key} {r.Id.Substring(0, 6)} is solid from above", hits.Count > 0);
            }
                yield return MigGo(0, sea);
                BuildMode.CameraOf(p)?.Stop();
                yield return Wait(4f);
            }
            else Check($"mig works {stage}: there are steps and a ramp at sea", false);
            var floors = field.Where(x => x.Key == "floor").ToList();
            var tops = floors.Count == 0 ? new List<(string, Vector3)>() : new List<(string, Vector3)>
            {
                ("the lower floor", RundPoint(floors.OrderBy(f => f.Pos[1]).ThenByDescending(f => f.Pos[0]).First().Pos)),
                ("the upper floor", RundPoint(floors.OrderByDescending(f => f.Pos[1]).ThenByDescending(f => f.Pos[0]).First().Pos)),
            };
            var roof = field.Where(x => x.Key == "roof" || x.Key == "roof.tile").OrderBy(x => x.Key, StringComparer.Ordinal).ToList();
            foreach (var r in roof.GroupBy(x => x.Key).Select(g => g.First())) tops.Add(("the " + r.Key, RundPoint(r.Pos) + Vector3.up * 3.5f));
            foreach (var (what, at) in tops)
            {
                BuildMode.CameraOf(p)?.Stop();
                yield return StandUp(pc, at + new Vector3(0.7f, 0f, 0.7f), at + Vector3.forward * 3f);
                yield return Wait(2f);
                float high = Hips().y - at.y;
                Info($"[mig] {stage}: on {what} the hips are {MigN(high)} above it");
                if (what.Contains("roof")) Info($"[mig] {stage}: (a pitched roof: the character may slide off; its solidity is the ray check above)");
                else Check($"mig works {stage}: the character stays up on {what}", !pc.GetPlayerCharacter().IsDead() && high > 0.1f, $"{high:F2} m");
            }
            yield return StandUp(pc, _field, _field + Vector3.forward);
        }
    }
}
